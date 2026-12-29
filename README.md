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

Windows ne sait pas dépasser 100 %. QuickSound passe par [Equalizer APO](https://sourceforge.net/projects/equalizerapo/), gratuit et libre, à installer une fois :

1. Dans la page Sortie, clique sur « Télécharger » et lance le fichier.
2. Dans la fenêtre d'Equalizer APO, coche ta sortie audio.
3. Redémarre le PC.

Le boost va ensuite de 100 à 300 % (+9,5 dB). Un son déjà fort peut saturer.

Tes réglages d'Equalizer APO sont gardés : QuickSound ajoute seulement une ligne `Include: QuickSound.txt` à `config.txt`. L'exemple livré avec Equalizer APO, qui baisse le son de 6 dB, est désactivé s'il n'a pas été modifié. Le boost s'arrête quand on quitte QuickSound.

## Installer ou mettre à jour

Windows 10 (1903 ou plus récent) ou 11, sans droits administrateur. Dans PowerShell :

```powershell
irm https://raw.githubusercontent.com/BinaryRulez/QuickSound/main/install.ps1 | iex
```

Ou télécharger `QuickSound.exe` depuis la [dernière version](https://github.com/BinaryRulez/QuickSound/releases/latest) et le lancer. L'exe n'est pas signé : si Windows affiche un avertissement, choisir « Informations complémentaires », puis « Exécuter quand même ».

QuickSound s'installe dans `%LOCALAPPDATA%\Programs\QuickSound` et démarre avec Windows. Il cherche une nouvelle version une fois par jour, sauf si on le désactive dans le menu.

Pour le retirer : Paramètres > Applications > Applications installées.

## Compiler

```
dotnet build QuickSound.sln -c Release
dotnet test QuickSound.sln -c Release
```

Une nouvelle version est publiée quand `<Version>` change dans `Directory.Build.props` sur `main`, avec sa section dans `CHANGELOG.md`.

Licence MIT.
