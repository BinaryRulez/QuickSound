# Changelog

Pour publier : changer `<Version>` dans `Directory.Build.props`, ajouter une section `## [x.y.z]` ici, pousser sur `main`.

## [1.1.0] - 2026-12-30

- Le boost du son s'installe tout seul, en un clic et sans programme tiers : QuickSound contient son propre module audio. Equalizer APO n'est plus nécessaire.
- Un son déjà fort ne grésille plus avec le boost : il est retenu juste sous le maximum.
- Menu « Retirer le boost du son… », qui remet Windows comme avant.

## [1.0.0] - 2026-12-29

- Liste des sorties et des micros : un clic change le périphérique actif. Un casque Bluetooth déconnecté est connecté au passage.
- Les périphériques non connectés sont marqués, ou masqués.
- Volume général, volume du micro et mic boost.
- Boost du son jusqu'à 300 %, avec Equalizer APO.
- Volume de chaque application.
- Molette sur l'icône pour changer le volume.
- Test du micro : barre de niveau, verdict (faible, normal, saturé) et retour audio.
- Français et anglais, recherche de mise à jour.
