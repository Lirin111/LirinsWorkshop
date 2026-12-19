# Lirin's Workshop

Autres langues : [English](README.md), [Polski](README.pl.md), [繁體中文](README.zh-Hant.md)

Lirin's Workshop est un petit programme Windows pour les joueurs aveugles. Il affiche tous les mods d'accessibilité publiés par Lirin111 sur GitHub, trouve vos jeux, et installe, met à jour et retire les mods d'une seule touche. Il fonctionne entièrement au clavier, avec NVDA, JAWS et le Narrateur.

Lirin's Workshop n'est pas lié aux créateurs des jeux.

## Téléchargement

Téléchargez le programme d'installation ici : https://github.com/Lirin111/LirinsWorkshop/releases/latest/download/LirinsWorkshopSetup.exe

Ce lien mène toujours à la dernière version. La page des versions indique la somme de contrôle sha256 de chaque programme d'installation : https://github.com/Lirin111/LirinsWorkshop/releases

## Installer Lirin's Workshop

1. Lancez LirinsWorkshopSetup.exe. Les droits d'administrateur ne sont pas nécessaires.
2. Choisissez la langue de l'installation, puis appuyez sur Entrée.
3. L'installation propose un dossier dans votre profil utilisateur. Appuyez sur Entrée pour l'accepter.
4. Cochez « Créer un raccourci sur le Bureau » avec la barre d'espace si vous le souhaitez, puis appuyez sur Entrée pour installer.
5. Sur la dernière page, « Démarrer Lirin's Workshop » est coché. Appuyez sur Entrée pour terminer.

Lirin's Workshop apparaît dans le menu Démarrer et dans Paramètres de Windows, Applications. Il se met à jour tout seul : quand une nouvelle version existe, il vous le demande, la télécharge, la vérifie, l'installe et redémarre.

### Quand Windows affiche un avertissement

Le programme d'installation n'est pas signé avec un certificat payant ; Windows SmartScreen peut donc afficher « Windows a protégé votre ordinateur » la première fois. Pour continuer :

1. Appuyez sur Tab jusqu'au lien « Informations complémentaires », puis appuyez sur Entrée.
2. Un bouton « Exécuter quand même » apparaît. Appuyez sur Tab jusqu'à ce bouton, puis appuyez sur Entrée.

Si votre navigateur indique que le fichier « n'est pas fréquemment téléchargé », ouvrez la liste des téléchargements, ouvrez le menu du fichier (dans Edge : le bouton « Autres actions » à côté du fichier), choisissez Conserver et confirmez avec « Conserver quand même ».

Ne désactivez pas SmartScreen ni votre antivirus pour cela. Vous pouvez vérifier que le fichier est authentique en comparant sa somme sha256 avec celle des notes de version ; dans PowerShell : Get-FileHash LirinsWorkshopSetup.exe

## Utiliser Lirin's Workshop

La fenêtre contient, dans cet ordre : Afficher (un filtre), Rechercher, la liste des mods, Détails, les boutons du mod sélectionné, Tout mettre à jour, Vérifier les mises à jour, Paramètres, Aide et le message d'état.

La liste a les colonnes Mod, État, Version installée, Dernière version et Jeu. L'état est toujours en toutes lettres, par exemple « mise à jour disponible », « installé », « non installé, jeu trouvé », « jeu introuvable », « nouveau » ou « installation manuelle ».

Pour installer un mod, sélectionnez-le et appuyez sur Entrée. Lirin's Workshop télécharge le mod, vérifie le téléchargement, sauvegarde chaque fichier du jeu qu'il remplace, installe un chargeur de mods comme MelonLoader si le mod en a besoin, et vérifie le résultat. En cas d'échec, toutes les modifications sont annulées. La désinstallation remet le dossier du jeu dans son état d'origine ; les fichiers que vous avez modifiés après l'installation sont conservés.

À chaque démarrage, Lirin's Workshop vérifie s'il existe une nouvelle version de lui-même, des mises à jour de vos mods et de nouveaux mods. Vous entendez un seul court résumé, par exemple « 2 mises à jour de mods, 1 nouveau mod : Example Access. »

## Touches

- Tab et Maj+Tab : passer d'une commande à l'autre.
- Flèches haut et bas, Origine, Fin, Page précédente, Page suivante, ou les premières lettres d'un nom : se déplacer dans la liste.
- Entrée dans la liste : installer ou mettre à jour le mod sélectionné.
- Suppr dans la liste : désinstaller le mod sélectionné, après confirmation.
- Touche Applications ou Maj+F10 : menu avec toutes les actions du mod sélectionné.
- F5 : vérifier à nouveau les jeux, les mods et les mises à jour.
- Ctrl+F : aller à Rechercher.
- Ctrl+U : mettre à jour tous les mods qui ont une mise à jour.
- Ctrl+L : aller à la liste.
- Ctrl+virgule : Paramètres.
- F1 : Aide.
- Échap : effacer la recherche, ou fermer une boîte de dialogue.
- Alt+F4 : fermer Lirin's Workshop.
- Chaque bouton et chaque étiquette a aussi sa propre lettre avec Alt, que les lecteurs d'écran annoncent.

## Jeux et mods pris en charge

- Broken Sword - Shadow of the Templars: Reforged : Broken Sword Reforged Access (Steam, GOG)
- Gibbous - A Cthulhu Adventure : Gibbous Access (Steam, GOG)
- The Secret of Monkey Island: Special Edition : Monkey Island Access (Steam, GOG)
- Overclocked: A History of Violence : Overclocked Access (Steam, GOG)
- The Longest Journey : The Longest Journey Access (Steam, GOG). Sa propre fenêtre d'installation s'ouvre.
- The Witcher: Enhanced Edition : Witcher Access (Steam, GOG). Windows demande les droits d'administrateur.
- Jitsu Squad : Jitsu Squad Accessibility (Steam). Sa propre fenêtre d'installation s'ouvre.
- MARVEL Cosmic Invasion : MARVEL Cosmic Invasion Accessibility (Steam). Sa propre fenêtre d'installation s'ouvre.
- Teenage Mutant Ninja Turtles: Shredder's Revenge : TMNT: Shredder's Revenge Accessibility (Steam). Sa propre fenêtre d'installation s'ouvre.
- The Drifter : The Drifter Accessibility Mod (Steam, GOG)
- Vampire Crawlers : Vampire Crawlers Accessibility (Steam)
- Hand of Fate : Hand of Fate Accessibility (Steam)
- Hand of Fate 2 : Hand of Fate 2 Accessibility (Steam, GOG)
- Silence : Silence Access (Steam)
- A Space for the Unbound : A Space for the Unbound Accessibility (Steam, GOG)
- Loco Motive : Loco Motive Accessibility (Steam, GOG)
- Slots and Daggers : Slots and Daggers Access (Steam)
- Hades II : Hades II Blind Accessibility (Steam, Epic), installé depuis Thunderstore avec Hell2Modding

Les nouveaux mods publiés par Lirin111 apparaissent automatiquement dans la liste, sans nouvelle version de Lirin's Workshop.

## Problèmes et solutions

- Le jeu est introuvable : sélectionnez le mod et utilisez Choisir le dossier du jeu. Choisissez le dossier qui contient le jeu.
- « le jeu est en cours de mise à jour » : Steam télécharge le jeu. Attendez la fin, puis appuyez sur F5.
- « inactif après une mise à jour du jeu » : le jeu a été mis à jour et a désactivé le mod. Réinstallez le mod.
- « version du jeu non prise en charge » : le mod ne fonctionne qu'avec une version du jeu. Attendez une mise à jour du mod.
- Windows demande une autorisation : le dossier du jeu est protégé, ou le programme d'installation du mod a besoin des droits d'administrateur. Lirin's Workshop lui-même ne s'exécute jamais en administrateur.
- Pas de voix dans le jeu : lancez votre lecteur d'écran avant le jeu.
- Le premier lancement d'un jeu avec MelonLoader est long et silencieux. C'est normal.
- Pas d'Internet : la liste de la dernière vérification est affichée.
- Autre chose : ouvrez les Paramètres, choisissez « Ouvrir le dossier des journaux », et joignez le journal le plus récent à un signalement sur https://github.com/Lirin111/LirinsWorkshop/issues

## Confidentialité

Lirin's Workshop télécharge uniquement depuis GitHub (les dépôts de Lirin111 et MelonLoader) et Thunderstore. Il n'envoie aucune donnée personnelle et n'a aucune télémétrie.

## Crédits et licences

Lirin's Workshop et les mods sont créés par Lirin111. La voix utilise Tolk de Davy Kager, le NVDA Controller Client de NV Access et l'API System Access. Le programme d'installation est fait avec Inno Setup de Jordan Russell et Martijn Laan. Les mods peuvent utiliser MelonLoader de LavaGang, et les mods de Hades II utilisent les paquets Hell2Modding et SGG_Modding. La liste complète et les textes des licences se trouvent dans THIRD-PARTY-NOTICES.txt.
