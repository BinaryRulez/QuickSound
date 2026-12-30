// The part of QuickSound that runs inside the sound engine of Windows (audiodg.exe): an "audio processing object"
// that multiplies the sound of an output, above 100 %. BoostModule.cs installs it and tells it how much.

#include <windows.h>
#include <math.h>
#include <string.h>
#include <new>
#include <audioenginebaseapo.h>

// {BD9C1C32-6C3F-4B1C-9E0D-5F2A7E9B41D6}, also in BoostModule.cs
static const GUID ModuleId = { 0xbd9c1c32, 0x6c3f, 0x4b1c, { 0x9e, 0x0d, 0x5f, 0x2a, 0x7e, 0x9b, 0x41, 0xd6 } };
static const GUID FloatFormat = { 3, 0, 0x10, { 0x80, 0, 0, 0xaa, 0, 0x38, 0x9b, 0x71 } };
static const wchar_t SettingsKey[] = L"SOFTWARE\\QuickSound\\Boost";
static volatile LONG g_alive = 0;

#include <stdio.h>
static void Log(const char* f, ...)
{
    va_list a; va_start(a, f); char t[600]; int n = sprintf_s(t, "%lu %lu ", GetTickCount(), GetCurrentProcessId()); vsprintf_s(t + n, 500, f, a); va_end(a);
    FILE* h; if (fopen_s(&h, "C:\\qslog\\log.txt", "a") == 0) { fprintf(h, "%s\n", t); fclose(h); }
}
static const char* G(REFGUID g) { static thread_local char t[8][20]; static thread_local int i; char* b = t[i++ % 8]; sprintf_s(b, 20, "%08lX", g.Data1); return b; }

class Module final : public IAudioProcessingObject, public IAudioProcessingObjectRT, public IAudioProcessingObjectConfiguration, public IAudioSystemEffects
{
    // Windows may put the object inside one of its own (COM aggregation): only this part then counts its own references.
    struct Inner final : IUnknown
    {
        Module* owner;
        volatile LONG count = 1;
        STDMETHODIMP QueryInterface(REFIID id, void** result) override { return owner->Find(id, result); }
        STDMETHODIMP_(ULONG) AddRef() override { return InterlockedIncrement(&count); }
        STDMETHODIMP_(ULONG) Release() override
        {
            LONG left = InterlockedDecrement(&count);
            if (left == 0) delete owner;
            return left;
        }
    } _inner;
    IUnknown* _outer;

    HANDLE _stop = nullptr, _thread = nullptr;
    volatile LONG _percent = 100;
    unsigned _channels = 0;
    float _gain = 1, _limit = 1, _recovery = 0;
    bool _locked = false; int _seen = 0;

    ~Module()
    {
        StopWatching();
        InterlockedDecrement(&g_alive);
    }

    HRESULT Find(REFIID id, void** result)
    {
        if (!result) return E_POINTER;
        if (id == __uuidof(IUnknown)) *result = &_inner;
        else if (id == __uuidof(IAudioProcessingObject)) *result = static_cast<IAudioProcessingObject*>(this);
        else if (id == __uuidof(IAudioProcessingObjectRT)) *result = static_cast<IAudioProcessingObjectRT*>(this);
        else if (id == __uuidof(IAudioProcessingObjectConfiguration)) *result = static_cast<IAudioProcessingObjectConfiguration*>(this);
        else if (id == __uuidof(IAudioSystemEffects)) *result = static_cast<IAudioSystemEffects*>(this);
        else { *result = nullptr; Log("QI refused %s", G(id)); return E_NOINTERFACE; }
        static_cast<IUnknown*>(*result)->AddRef();
        return S_OK;
    }

    // ---- The setting ----

    void Read(HKEY key)
    {
        DWORD percent = 100, size = sizeof percent;
        if (RegGetValueW(key, nullptr, L"Percent", RRF_RT_REG_DWORD, nullptr, &percent, &size) != ERROR_SUCCESS || percent < 100) percent = 100;
        InterlockedExchange(&_percent, percent > 300 ? 300 : percent); // any user may write it: never more than what the window offers
    }

    static DWORD WINAPI Watch(void* self)
    {
        auto module = static_cast<Module*>(self);
        HKEY key;
        if (RegOpenKeyExW(HKEY_LOCAL_MACHINE, SettingsKey, 0, KEY_READ, &key) != ERROR_SUCCESS) return 0;
        HANDLE events[] = { module->_stop, CreateEventW(nullptr, FALSE, FALSE, nullptr) };
        while (events[1] && RegNotifyChangeKeyValue(key, FALSE, REG_NOTIFY_CHANGE_LAST_SET, events[1], TRUE) == ERROR_SUCCESS)
        {
            module->Read(key); // after asking to be told: no change is missed
            if (WaitForMultipleObjects(2, events, FALSE, INFINITE) != WAIT_OBJECT_0 + 1) break;
        }
        RegCloseKey(key);
        if (events[1]) CloseHandle(events[1]);
        return 0;
    }

    void StopWatching()
    {
        if (_thread)
        {
            SetEvent(_stop);
            WaitForSingleObject(_thread, INFINITE);
            CloseHandle(_thread);
        }
        if (_stop) CloseHandle(_stop);
        _stop = _thread = nullptr;
    }

    static bool Usable(IAudioMediaType* type, UNCOMPRESSEDAUDIOFORMAT& format)
    {
        return SUCCEEDED(type->GetUncompressedAudioFormat(&format)) && format.guidFormatType == FloatFormat && format.dwBytesPerSampleContainer == sizeof(float);
    }

    HRESULT Check(IAudioMediaType* other, IAudioMediaType* asked, IAudioMediaType** supported)
    {
        if (!asked || !supported) return E_POINTER;
        UNCOMPRESSEDAUDIOFORMAT x = {}, y = {}; asked->GetUncompressedAudioFormat(&x); if (other) other->GetUncompressedAudioFormat(&y); Log("Format asked %s %lu ch %lu b %.0f, other %s %lu ch %lu b %.0f", G(x.guidFormatType), x.dwSamplesPerFrame, x.dwBytesPerSampleContainer, x.fFramesPerSecond, G(y.guidFormatType), y.dwSamplesPerFrame, y.dwBytesPerSampleContainer, y.fFramesPerSecond);
        *supported = nullptr;
        UNCOMPRESSEDAUDIOFORMAT a = {}, b = {};
        bool hasOther = other && Usable(other, b);
        if (Usable(asked, a) && (!other || (hasOther && a.dwSamplesPerFrame == b.dwSamplesPerFrame && a.fFramesPerSecond == b.fFramesPerSecond)))
        {
            (*supported = asked)->AddRef();
            _channels = a.dwSamplesPerFrame; // Windows asks for it before it starts the sound
            return S_OK;
        }
        if (!hasOther) return APOERR_FORMAT_NOT_SUPPORTED;
        (*supported = other)->AddRef(); // both sides must be the same
        return S_FALSE;
    }

public:
    Module(IUnknown* outer)
    {
        _inner.owner = this;
        _outer = outer ? outer : &_inner;
        InterlockedIncrement(&g_alive);
    }

    IUnknown* Identity() { return &_inner; }

    STDMETHODIMP QueryInterface(REFIID id, void** result) override { return _outer->QueryInterface(id, result); }
    STDMETHODIMP_(ULONG) AddRef() override { return _outer->AddRef(); }
    STDMETHODIMP_(ULONG) Release() override { return _outer->Release(); }

    // ---- IAudioProcessingObject ----

    STDMETHODIMP Reset() override { Log("Reset"); return S_OK; }

    STDMETHODIMP GetLatency(HNSTIME* time) override
    {
        Log("Latency");
        if (!time) return E_POINTER;
        *time = 0;
        return S_OK;
    }

    STDMETHODIMP GetRegistrationProperties(APO_REG_PROPERTIES** result) override
    {
        Log("Properties");
        if (!result) return E_POINTER;
        auto properties = static_cast<APO_REG_PROPERTIES*>(CoTaskMemAlloc(sizeof(APO_REG_PROPERTIES))); // has room for one interface
        *result = properties;
        if (!properties) return E_OUTOFMEMORY;
        memset(properties, 0, sizeof *properties);
        properties->clsid = ModuleId;
        properties->Flags = static_cast<APO_FLAG>(APO_FLAG_DEFAULT | APO_FLAG_INPLACE);
        wcscpy_s(properties->szFriendlyName, L"QuickSound");
        properties->u32MajorVersion = 1;
        properties->u32MinInputConnections = properties->u32MaxInputConnections = 1;
        properties->u32MinOutputConnections = properties->u32MaxOutputConnections = 1;
        properties->u32MaxInstances = 0xffffffff;
        properties->u32NumAPOInterfaces = 1;
        properties->iidAPOInterfaceList[0] = __uuidof(IAudioProcessingObject);
        return S_OK;
    }

    STDMETHODIMP Initialize(UINT32 n, BYTE*) override { Log("Initialize %u", n); return S_OK; }
    STDMETHODIMP IsInputFormatSupported(IAudioMediaType* output, IAudioMediaType* asked, IAudioMediaType** supported) override { return Check(output, asked, supported); }
    STDMETHODIMP IsOutputFormatSupported(IAudioMediaType* input, IAudioMediaType* asked, IAudioMediaType** supported) override { Log("(output)"); return Check(input, asked, supported); }

    STDMETHODIMP GetInputChannelCount(UINT32* count) override
    {
        Log("Channels %u", _channels);
        if (!count) return E_POINTER;
        *count = _channels;
        return S_OK;
    }

    // ---- IAudioProcessingObjectConfiguration ----

    STDMETHODIMP LockForProcess(UINT32 inputs, APO_CONNECTION_DESCRIPTOR** in, UINT32 outputs, APO_CONNECTION_DESCRIPTOR** out) override
    {
        if (_locked) return APOERR_APO_LOCKED;
        Log("Lock %u %u", inputs, outputs);
        if (inputs != 1 || outputs != 1 || !in || !out) return APOERR_NUM_CONNECTIONS_INVALID;
        UNCOMPRESSEDAUDIOFORMAT a = {}, b = {};
        if (!Usable(in[0]->pFormat, a) || !Usable(out[0]->pFormat, b) || a.dwSamplesPerFrame != b.dwSamplesPerFrame) return APOERR_FORMAT_NOT_SUPPORTED;
        _channels = a.dwSamplesPerFrame;
        _recovery = 1 - expf(-1 / (0.15f * a.fFramesPerSecond));
        HKEY key;
        if (RegOpenKeyExW(HKEY_LOCAL_MACHINE, SettingsKey, 0, KEY_READ, &key) == ERROR_SUCCESS)
        {
            Read(key);
            RegCloseKey(key);
        }
        _gain = _percent / 100.0f;
        _limit = 1;
        _stop = CreateEventW(nullptr, TRUE, FALSE, nullptr);
        if (_stop) _thread = CreateThread(nullptr, 0, Watch, this, 0, nullptr); // without it the sound still plays, with the present boost
        _locked = true;
        Log("Locked percent %ld", _percent);
        return S_OK;
    }

    STDMETHODIMP UnlockForProcess() override
    {
        if (!_locked) return APOERR_ALREADY_UNLOCKED;
        StopWatching();
        _locked = false;
        Log("Unlock, flags seen %d", _seen);
        return S_OK;
    }

    // ---- IAudioProcessingObjectRT: called about a hundred times a second, must never wait ----

    STDMETHODIMP_(UINT32) CalcInputFrames(UINT32 frames) override { if (!(_seen & 256)) Log("CalcIn"); _seen |= 256; return frames; }
    STDMETHODIMP_(UINT32) CalcOutputFrames(UINT32 frames) override { if (!(_seen & 512)) Log("CalcOut"); _seen |= 512; return frames; }

    STDMETHODIMP_(void) APOProcess(UINT32, APO_CONNECTION_PROPERTY** in, UINT32, APO_CONNECTION_PROPERTY** out) override
    {
        const UINT32 frames = in[0]->u32ValidFrameCount;
        _seen |= 1 << in[0]->u32BufferFlags;
        auto from = reinterpret_cast<const float*>(in[0]->pBuffer);
        auto to = reinterpret_cast<float*>(out[0]->pBuffer);
        out[0]->u32ValidFrameCount = frames;
        out[0]->u32BufferFlags = in[0]->u32BufferFlags;
        const size_t size = size_t(frames) * _channels * sizeof(float);
        if (in[0]->u32BufferFlags != BUFFER_VALID)
        {
            if (in[0]->u32BufferFlags == BUFFER_SILENT) memset(to, 0, size);
            return;
        }
        const float wanted = _percent / 100.0f;
        if (wanted == 1 && _gain == 1)
        {
            _limit = 1;
            if (to != from) memmove(to, from, size);
            return;
        }
        const float Highest = 0.99f; // beyond 1 the sound card cuts the wave, which crackles
        const float step = frames ? (wanted - _gain) / frames : 0; // no click when the setting moves
        for (UINT32 i = 0; i < frames; i++, from += _channels, to += _channels)
        {
            _gain += step;
            float peak = 0;
            for (unsigned c = 0; c < _channels; c++) peak = fmaxf(peak, fabsf(from[c]));
            peak *= _gain;
            // Too loud: lowered at once, and given back slowly.
            _limit += (1 - _limit) * _recovery;
            if (peak * _limit > Highest) _limit = Highest / peak;
            const float factor = _gain * _limit;
            for (unsigned c = 0; c < _channels; c++) to[c] = from[c] * factor;
        }
        if (frames) _gain = wanted;
    }
};

class Factory final : public IClassFactory
{
public:
    STDMETHODIMP QueryInterface(REFIID id, void** result) override
    {
        if (!result) return E_POINTER;
        *result = id == __uuidof(IUnknown) || id == __uuidof(IClassFactory) ? this : nullptr;
        return *result ? S_OK : E_NOINTERFACE;
    }
    STDMETHODIMP_(ULONG) AddRef() override { return 2; } // lives as long as the library
    STDMETHODIMP_(ULONG) Release() override { return 1; }
    STDMETHODIMP CreateInstance(IUnknown* outer, REFIID id, void** result) override
    {
        if (!result) return E_POINTER;
        *result = nullptr; Log("Create outer %d iid %s", outer != nullptr, G(id));
        if (outer && id != __uuidof(IUnknown)) return CLASS_E_NOAGGREGATION;
        auto module = new (std::nothrow) Module(outer);
        if (!module) return E_OUTOFMEMORY;
        HRESULT hr = module->Identity()->QueryInterface(id, result);
        module->Identity()->Release();
        return hr;
    }
    STDMETHODIMP LockServer(BOOL lock) override
    {
        if (lock) InterlockedIncrement(&g_alive);
        else InterlockedDecrement(&g_alive);
        return S_OK;
    }
};
static Factory g_factory;

STDAPI DllCanUnloadNow() { return g_alive == 0 ? S_OK : S_FALSE; }

STDAPI DllGetClassObject(REFCLSID id, REFIID iid, void** result)
{
    return id == ModuleId ? g_factory.QueryInterface(iid, result) : CLASS_E_CLASSNOTAVAILABLE;
}
