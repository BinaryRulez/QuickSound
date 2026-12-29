# QuickSound - install or update (current user, no admin rights needed)
#
#   irm https://raw.githubusercontent.com/BinaryRulez/QuickSound/main/install.ps1 | iex
#
# Downloads the latest release and runs it: the exe installs itself in
# %LOCALAPPDATA%\Programs\QuickSound, closes any running copy and starts.
# Set $env:QUICKSOUND_NO_LAUNCH = '1' to install without starting it.

& {
    $ErrorActionPreference = 'Stop'
    $ProgressPreference = 'SilentlyContinue' # much faster downloads in Windows PowerShell 5.1

    $url = 'https://github.com/BinaryRulez/QuickSound/releases/latest/download/QuickSound.exe'
    $setup = Join-Path ([IO.Path]::GetTempPath()) ("QuickSound-setup-{0}.exe" -f [guid]::NewGuid().ToString('N'))

    [Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12

    try {
        Write-Host 'Downloading QuickSound...'
        Invoke-WebRequest -Uri $url -OutFile $setup -UseBasicParsing

        $arguments = @('--install', '--silent')
        if ($env:QUICKSOUND_NO_LAUNCH) { $arguments += '--no-launch' }

        Write-Host 'Installing...'
        # Wait for the installer only, not for the app it starts.
        $process = Start-Process -FilePath $setup -ArgumentList $arguments -PassThru
        $null = $process.Handle
        $process.WaitForExit()

        switch ($process.ExitCode) {
            0 {
                $version = (Get-Item (Join-Path $env:LOCALAPPDATA 'Programs\QuickSound\QuickSound.exe')).VersionInfo.ProductVersion
                Write-Host "QuickSound $version is installed." -ForegroundColor Green
                if (-not $env:QUICKSOUND_NO_LAUNCH) {
                    Write-Host 'Look for its icon in the notification area. Right-click it for options.'
                }
            }
            2 {
                Write-Host 'Another QuickSound is running and could not be closed.' -ForegroundColor Red
                Write-Host 'Quit it from its tray icon (right-click > Quit), then run this command again.' -ForegroundColor Red
            }
            default {
                Write-Host "The QuickSound installer failed (exit code $($process.ExitCode))." -ForegroundColor Red
            }
        }
    }
    catch {
        Write-Host "QuickSound could not be installed: $($_.Exception.Message)" -ForegroundColor Red
    }
    finally {
        Remove-Item -LiteralPath $setup -Force -ErrorAction SilentlyContinue
    }
}
