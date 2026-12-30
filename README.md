# QuickSound

Tout le son de Windows derrière une icône : un haut-parleur jaune près de l'horloge.

![La fenêtre de QuickSound](docs/fenetre.png)

- **Molette sur l'icône** : change le volume, comme sur celle de Windows.
- **Clic gauche** : ouvre la fenêtre.
- **Clic droit** : change de sortie ou de micro directement dans le menu, coupe le son, teste le micro.

## La fenêtre

| Page | Ce qu'on y règle |
|---|---|
| **Sortie** | Volume général, boost, périphérique de sortie |
| **Micro** | Volume du micro, mic boost, test, périphérique d'entrée |
| **Applications** | Le volume de chaque application |

- **Changer de périphérique** : un clic dessus. Il devient actif partout, y compris pour les appels.
- **Bluetooth** : un appareil jumelé mais éteint ou éloigné est marqué « Déconnecté ». Un clic demande à Windows de le connecter, puis le rend actif.
- **Masquer les périphériques non connectés** : la case est en bas de la liste, et dans le menu.
- **Mic boost** : les niveaux viennent de la carte son, souvent 0, +10, +20 et +30 dB. Beaucoup de micros USB et Bluetooth n'en ont pas, et la fenêtre le dit.

## Tester le micro

« Tester le micro » affiche une barre de niveau et un verdict sur les 3 dernières secondes : aucun son, faible, normal ou saturé.

« Retour audio » permet de s'entendre, avec un léger retard. Sans casque, le micro reprend le son des haut-parleurs, d'où un risque d'écho ou de sifflement.

Rien n'est enregistré. Le micro est fermé dès que le test s'arrête ou que la fenêtre se ferme.

## Boost du son

Windows ne sait pas dépasser 100 %. QuickSound contient donc son propre petit module audio, sans programme tiers ni téléchargement :

1. Dans la page Sortie, clique sur « Installer ».
2. Réponds « Oui » quand Windows demande les droits administrateur. Le son se coupe quelques secondes.

Le boost va ensuite de 100 à 300 %. Le son est retenu juste sous le maximum : un son déjà fort gagne donc moins, mais ne grésille pas. Le boost s'arrête quand on quitte QuickSound.

- **Ce que ça change dans Windows** : sans signature de Microsoft, un module audio n'est accepté que si cette vérification est désactivée (`DisableProtectedAudioDG`). Elle l'est alors pour tous les modules audio, et certains contenus protégés contre la copie pourraient refuser de jouer.
- **Une nouvelle sortie** (casque branché plus tard, pilote réinstallé) : un clic sur « Activer ».
- **Tout remettre comme avant** : clic droit sur l'icône, « Retirer le boost du son… ». La désinstallation de QuickSound le propose aussi, sauf en mode silencieux.
- **Si tu utilisais Equalizer APO** pour la version 1.0.0 : QuickSound n'en a plus besoin et y retire son réglage. Tu peux le désinstaller.

Le boost demande un Windows 64 bits sur processeur Intel ou AMD.

## Installer ou mettre à jour

Windows 10 (1903 ou plus récent) ou 11, sans droits administrateur (sauf pour le boost). Dans PowerShell :

```powershell
irm https://raw.githubusercontent.com/BinaryRulez/QuickSound/main/install.ps1 | iex
```

Ou télécharger `QuickSound.exe` depuis la [dernière version](https://github.com/BinaryRulez/QuickSound/releases/latest) et le lancer. L'exe n'est pas signé : si Windows affiche un avertissement, choisir « Informations complémentaires », puis « Exécuter quand même ».

QuickSound s'installe dans `%LOCALAPPDATA%\Programs\QuickSound` et démarre avec Windows. Il cherche une nouvelle version une fois par jour, sauf si on le désactive dans le menu.

Pour le retirer : Paramètres > Applications > Applications installées.

## Compiler

```
powershell build/build-module.ps1   # le module du boost, avec les outils C++ de Visual Studio
dotnet build QuickSound.sln -c Release
dotnet test QuickSound.sln -c Release
```

Une nouvelle version est publiée quand `<Version>` change dans `Directory.Build.props` sur `main`, avec sa section dans `CHANGELOG.md`.

Licence MIT.
