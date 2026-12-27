# Journal des modifications

Les changements importants de ce projet sont consignés dans ce fichier. Le projet
utilise le versionnement sémantique.

## [Non publié]

# 2.11.0.0

- **Fournisseurs** : ajout de PDS (Pure Driving School) et d’Apex dans Synchronisation. L’abréviation `PDS` reste reconnue dans les fichiers et les réglages existants ; les dossiers `PDS` sont conservés.
- **Reconnaissance GT3** : chez PDS et Apex, `GTS` indique la catégorie GT3 si elle n’est pas déjà connue. Une fois la catégorie GT3 établie, une marque non ambiguë permet de reconnaître le modèle.
- **Résultats de synchronisation** : nouveau filtre Doublons, Filtrés et Erreurs, combinable avec le filtre Week. Libellés CDA et PDS harmonisés.
- **Maintenance** : mutualisation de la pagination, des filtres, du choix de la Week, des réglages et de la gestion des copies G61, sans changement des règles existantes.

# 2.10.0.0

Cette version mineure reprend les nouveautés de la 2.9.12.54, qui reste disponible telle quelle.

- **Synchronisation** : catégories TCR, Caterham et Monoplace ; reconnaissance des dossiers `Grid and Go` dans Téléchargements et nouveaux alias de circuits, dont `Petersburg` et les variantes de Paul Ricard.
- **Monoplaces** : reconnaissance des F3, SFL et SF23 ; copie des setups SF23 communs vers les dossiers Honda et Toyota.
- **Copie G61** : les fichiers strictement identiques déjà présents sortent de la liste « À copier ». Si les contenus diffèrent, il reste possible de conserver les deux.

# 2.9.12.54

- Synchronisation : catégories TCR, Caterham et Monoplace. Reconnaissance de l’Elantra, de la MX-5, de la GR86 et de la BMW M2 Racing dans TCR ; le sigle PCC seul ne suffit pas à identifier la voiture.
- Reconnaissance du dossier `Grid and Go` dans Téléchargements et ajout des alias de circuits `Petersburg` et Paul Ricard.
- Monoplaces : reconnaissance de F3, SFL et SF23. Un setup SF23 commun peut être copié dans les dossiers Honda et Toyota.
- Copie G61 : les fichiers strictement identiques à destination sont marqués comme déjà présents et quittent la liste « À copier ». Si le contenu diffère, l’option « Conserver les deux » reste disponible.

# 2.9.12.53

- Reconnaissance du Circuit Paul Ricard (`PaulRicard`, `LeCastellet)) et de Winchester Speedway, sans imposer de tracé par défaut.
- Reconnaissance de Bugatti Circuit comme tracé du Mans lorsqu’il est indiqué.
- Dans G61 Perso et Team, le Circuit Paul Ricard utilise le dossier `Paul-Pastis` et le tracé Bugatti utilise un dossier `Bugatti Circuit` distinct du Mans classique.

# 2.9.12.52

- Correction du dossier iRacing de la Cadillac V-Series.R GTP : HYMO / Track Titan utilise désormais `cadillacvseriesrgtp`. L’ancien nom reste reconnu comme alias.

# 2.9.12.51

- Les alias génériques Lamborghini, dont `LamboGT3` et `LGT3`, reconnaissent la Temerario GT3.
- Les noms explicites, les dossiers Track Titan et les Huracán déjà enregistrées restent distincts.

# 2.9.12.50

- Ajout de la Lamborghini Temerario GT3 au catalogue et à la surveillance HYMO / Track Titan lorsque la catégorie GT3 est sélectionnée.
- Dans Track Titan, le dossier de la voiture permet de distinguer la Temerario de la Huracán, même quand les fichiers contiennent seulement `LamboGT3`.

# 2.9.12.49

- Les dossiers des sources configurées sont prioritaires pour identifier le fournisseur, le circuit et la voiture. La catégorie est déduite de la voiture reconnue.
- Un désaccord entre la voiture du dossier et celle du fichier est signalé dans « À vérifier » et exclu de la sélection automatique des setups identifiés.
- GO Setups GT3 : reconnaissance à partir de la marque, notamment `Pork` pour Porsche et `Maca` pour McLaren, sans remplacer un modèle explicite.
- Reconnaissance de `570GT4` comme McLaren 570S GT4.

# 2.9.12.48

- Import ZIP : les entrées visant le même fichier sont traitées une seule fois si leur contenu est identique. Un contenu différent déclenche toujours une erreur.
- Synchronisation : bilan par archive, avec le nom et le motif des setups filtrés.
- Reconnaissance de la Week dans les formats compacts comme `26S4W12`. Le nom de la sous-archive peut compléter la voiture et la Week manquantes.
- Nouveaux alias voitures : `AMGT3`, `MercedesGT3`, `CorvetteGT3` et `499P`.
- Reconnaissance de `Portland` (Portland International Raceway) et `BendGT` (The Bend, GT Circuit).

# 2.9.12.47

- Nouveaux alias GT3 : `NSXGT3`, `AMRGT3`, `VantageGT3`, `R8GT3`, `R8EVOII`, `296GT3`, `MustangGT3`, `LGT3`, `HuracanGT3`, `LamboGT3`, `AMGGT3`, `MercGT3`, `992GT3`, `992R` et `720GT3`.
- Nouveaux alias GT4 (`AMRGT4`, `570SGT4`, `AMGGT4`), GTE (`M8GTE`, `C8GTE`, `GTE_C8`, `CorvetteGTE`, `488GTE`) et GTP (`499GTP`).
- Les mentions Cup restent prioritaires sur les nouveaux alias courts de Porsche 992.
- Reconnaissance des circuits The Bend, `RATL` (Road Atlanta), `RAMER` (Road America) et `Canadian` (Canadian Tire Motorsport Park).

# 2.9.12.46

- Contour cyan pour les cases décochées et espace entre les cases et les lignes de la Bibliothèque et de la Synchronisation.
- Reconnaissance de `963` comme Porsche 963 GTP pour Grid & Go, et des alias GT4 `MercGT4` et `718GT4`.
- Message explicite en synchronisation quand la catégorie du setup n’est pas reconnue.

# 2.9.12.45

- Nouvelle option de copie des fichiers de télémétrie `.blap`, `.olap` et `.ibt` depuis les dossiers surveillés actifs, en mode manuel ou automatique.
- Classement dans `Télémétrie/<voiture>`, sans déplacer les originaux ni écraser les fichiers existants.
- Bouton « Compléter » dans Synchronisation pour identifier la voiture si nécessaire, avec mémorisation du choix pour le fichier inchangé.

# 2.8.12.45

- iRacing Setup Manager devient Setup Paddock, sans changement des dossiers de données ni des réglages existants.
- Nouveau tableau de bord et thème sombre cyan harmonisé sur l’ensemble des écrans.
- Logo original et icônes de navigation conservés.

# 1.8.12.45

- L’import ZIP et RAR ignore les métadonnées macOS (`._*` et `__MACOSX`) pour éviter les erreurs lors de la lecture des archives imbriquées.

# 1.8.12.44

- Export des setups depuis la Bibliothèque : un ZIP principal contenant un ZIP par voiture, avec aperçu, filtre par date et suivi des setups exportés.
- Import des archives ZIP et RAR imbriquées jusqu’à deux niveaux.
- Nouveau logo dans l’application et pour l’icône Windows.
- Notification discrète au démarrage lorsqu’une mise à jour est disponible.
- Onglets renommés « Copie vers G61 Perso » et « Copie vers G61 Team », sans modification des destinations.

# 1.7.12.44

- Suppression groupée de 500 setups refusés depuis la bibliothèque, avec confirmation, historique et nettoyage des dossiers d’archive vides.
- Suppression groupée des fichiers sources signalés comme doublons dans la synchronisation.
- Nouvelle vérification SHA-256 avant chaque suppression de doublon, sans jamais supprimer la copie conservée dans l’archive.
- Protection des archives ZIP et RAR mixtes : elles ne sont pas supprimées automatiquement si tous leurs setups ne sont pas des doublons.

# 1.6.12.44

- Actions groupées étendues à 500 setups dans « À vérifier » et dans les copies vers iRacing et iRacing Team.
- Identification précise des conflits de copie : fichier strictement identique, contenu différent ou fichier impossible à comparer.
- Application d’un même choix à plusieurs conflits sélectionnés.
- Possibilité d’ignorer les conflits non résolus uniquement pour la copie en cours, sans les masquer définitivement.

# 1.5.12.44

- Correction du tableau « À vérifier » : chargement immédiat de la page suivante lorsque les 100 lignes visibles ont toutes été validées ou refusées.
- Ajout de l’Aston Martin Valkyrie AMR-LMH en GTP avec son dossier iRacing `amvalkyriegtp` et ses alias, dont `Valk`.

# 1.4.12.43

- MAJ01 : uniformisation des noms de fournisseurs dans les dossiers d’archive.
- MAJ01 : utilisation des noms complets officiels des circuits, tout en conservant les alias pour la reconnaissance.
- MAJ01 : conservation des quatre formats de Week (`Week 01` à `Week 13`, `Week NEC`, `Sans Week` et `Week inconnue`).
- MAJ01 : aperçu sécurisé avant la migration des archives existantes, sans écrasement.
- Ajout de « Tout désélectionner » dans les copies iRacing et conservation de la sélection lors de l’utilisation des filtres.
- Suppression sécurisée des dossiers d’archive devenus vides après un reclassement réussi.
- Correction des modifications groupées lorsque certains champs restent à identifier.
- Rétablissement du choix de Week avant validation, avec prise en charge des Weeks numériques, NEC et Sans Week.

# 1.3.12.41

- Présentation compacte des résultats de synchronisation avec détails dépliables.
- Badges colorés pour distinguer immédiatement les fichiers importés, ignorés, en doublon ou en erreur.
- Affichage du fichier en cours et de compteurs détaillés pendant l’analyse.

# 1.3.12.40

- Attribution automatique de la Dallara P217 lorsque la catégorie LMP2 est reconnue sans voiture.
- Attribution automatique de la Ligier JS P320 lorsque la catégorie LMP3 est reconnue sans voiture.
- Reconnaissance de l’alias Grid & Go `911RSR` pour la Porsche 911 RSR GTE.
- Reconnaissance des alias GT4 `M4GT4`, `MustangGT4` et `MGT4`.

# 1.3.12.39

- Reconnaissance du dossier Track Titan « Circuit des 24 Heures du Mans - 24 Heures du Mans » comme Le Mans avec sa configuration.
- Protection des tableaux contre les chargements concurrents lors d’un défilement rapide.
- Conservation de la position de lecture et annulation des chargements lorsque la page est quittée.
- Ajout d’un test simulant 30 000 demandes rapides de chargement.

# 1.3.12.38

- Renforcement de SQLite avec WAL, attente contrôlée et reprise après verrouillage temporaire.
- Synchronisation accélérée grâce à la mémorisation des fichiers déjà examinés et au traitement des seuls fichiers nouveaux ou modifiés.
- Chargement progressif des tableaux par pages, recherches temporisées et actualisations ciblées sans déplacer la lecture.
- Copies et extractions atomiques, enregistrement après chaque réussite et reprise après interruption.
- Extraction limitée aux setups `.sto` présents dans les archives ZIP et RAR.
- Isolation des tâches secondaires de démarrage afin qu’un échec n’empêche pas les suivantes.
- Tests de résistance avec 30 000 setups, débordement de surveillance, SQLite occupée et interruptions de fichiers.

# 1.3.11.38

- Gestion complète des Weeks numériques, de Week NEC, de Sans Week et de Week inconnue dans SQLite.
- Affichage et filtrage des Weeks dans la bibliothèque, la validation, la synchronisation et les copies iRacing.
- Choix conditionnel d’une Week pour les setups inconnus, sans remplacer les Weeks déjà connues.
- Lecture enrichie de l’arborescence HYMO Track Titan et nouveaux alias HYMO GTE.
- Activation indépendante et persistante des sources Téléchargements et HYMO.
- Correction groupée avec aperçu, confirmation et historique individuel.
- Harmonisation des boutons, de leurs couleurs et de leurs états interactifs.
- Déplacement de l’onglet « À vérifier » sous « Synchronisation ».

# 1.2.10.38

- Lecture de l’année et de la saison depuis les dossiers HYMO Track Titan, par exemple `2026/Season 3`.
- Priorité donnée à la saison de l’arborescence Track Titan sur celle éventuellement présente dans le nom du setup.

# 1.2.10.37

- Réparation automatique des bases dont la migration Week était enregistrée sans que la colonne existe réellement.
- Vérification physique du schéma SQLite à chaque démarrage avant les lectures du tableau de bord.
- Affichage du chemin dynamique Track Titan de HYMO dans les paramètres, sans sélection manuelle trompeuse.

# 1.2.10.36

- Ajout de la Week dans la base locale et dans l’arborescence générale des archives.
- Détection des semaines 1 à 13 dans les noms de fichiers et les dossiers sources.
- Ajout d’OP1 : surveillance limitée aux dossiers `Track Titan` des voitures appartenant aux catégories sélectionnées.
- Attribution automatique à HYMO, sans surveiller les autres dossiers iRacing, Garage61 ou Team.

# 1.2.10.35

- Reconnaissance des marques seules comme leur modèle GT3 pour les fichiers Grid & Go uniquement.
- Conservation de la priorité des modèles explicites GT4, GTE, GTP et PCUP.

# 1.2.10.34

- Ajout d’un espacement plus lisible entre les informations des setups à vérifier.
- Affichage de la voiture, du circuit et de la saison dans des badges colorés distincts.

# 1.2.10.33

- Virtualisation explicite des tableaux Synchronisation, Bibliothèque et À vérifier.
- Conservation de la position de lecture pendant l’ajout de nouvelles lignes.
- Suppression des recalculs complets de la Bibliothèque à chaque import.
- Ajout d’index rapides pour les tableaux Bibliothèque, Synchronisation et À vérifier.
- Actualisation du tableau de bord regroupée à une fois par seconde au maximum.
- Harmonisation des couleurs des fournisseurs, catégories et statuts entre les tableaux.
- Ajout du filtre Identification et de la sélection des setups entièrement identifiés.
- Un setup est identifié lorsque fournisseur, catégorie, voiture, circuit et saison sont reconnus.

# 1.2.9.33

- Analyse immédiate des fichiers anciens et contrôle prudent accéléré des nouveaux téléchargements.
- Suppression des remises en file inutiles pendant la surveillance et les analyses périodiques.
- Conservation de la position des tableaux lors de l’ajout de nouvelles lignes.
- Affichage explicite des champs fournisseur, catégorie, voiture et circuit dans À vérifier.
- Nouvelle sélection groupée limitée aux setups entièrement identifiés.

# 1.2.9.32

- Comparaison des noms de fichiers avec le catalogue central des voitures iRacing.
- Reconnaissance de ARXGTP, CadillacGTP, PorscheGTP, FerrariGTP et 963GTP.
- Détection par constructeur et catégorie lorsque la correspondance est unique.
- Ajout des nouvelles lignes à la fin des tableaux Synchronisation, Bibliothèque et À vérifier.
- Défilement automatique vers la dernière ligne ajoutée sans réinitialiser les filtres.

# 1.2.9.31

- Reconnaissance des marqueurs de catégorie collés au nom de la voiture.
- Prise en charge généralisée de GT3, GT4, GTE, LMP2, LMP3, GTP et PCUP.
- Ajout de l’alias compact VantageGT4 pour l’Aston Martin Vantage GT4.

# 1.2.9.30

- Application stricte du filtre de catégories pendant les synchronisations manuelles et automatiques.
- Les catégories décochées ou non identifiées ne sont plus importées.
- Ajout de tests couvrant les catégories inconnues et l’absence de sélection.

# 1.2.9.29

- Remplacement des sélecteurs personnalisés par des cases à cocher Windows fiables.
- Conservation de la présentation en cartes et de la logique de filtrage des fournisseurs et catégories.

# 1.2.9.28

- Rétablissement d’un témoin de sélection visible pour chaque fournisseur et chaque catégorie.
- Affichage d’un cercle vide pour les options désélectionnées et d’une coche bleue pour les options actives.

# 1.2.9.27

- Modernisation du tableau de bord avec cartes, graphiques et chronologie.
- Uniformisation des filtres et ajout de pastilles supprimables.
- Amélioration visuelle des tableaux, statuts et états vides.
- Nouvelle présentation des fournisseurs et catégories dans la synchronisation.
- Sélection rapide de tous les fournisseurs ou de toutes les catégories.

# 1.2.8.27

- Conserve le raccourci du Bureau existant pendant une mise à jour afin de ne
  plus réinitialiser sa position, son apparence ou les choix de l'utilisateur.
- Utilise explicitement l'icône intégrée à l'application lors de la création
  d'un nouveau raccourci.

# 1.2.8.26

- Affiche la progression réelle et le volume téléchargé pendant une mise à jour.
- Traduit les limites GitHub, délais et coupures réseau en messages compréhensibles.
- Mémorise la version attendue avant installation et confirme automatiquement le
  succès ou l’échec lors du redémarrage de l’application.

- Transforme la synchronisation en suivi temps réel avec progression par fichier,
  récapitulatif, arrêt propre et protection contre les lancements simultanés.
- Conserve deux modes explicites : manuel, ou automatique uniquement lorsque
  l'utilisateur l'active dans Paramètres ; ce choix reste désactivé par défaut.
- Rend les copies d'archive atomiques afin qu'une interruption ne laisse aucun
  fichier final incomplet.

- Ajoute la correction manuelle des métadonnées depuis l’onglet À vérifier,
  avec reclassement sécurisé du fichier archivé et historique du changement.
- Permet de mémoriser des abréviations personnelles de voitures et circuits,
  puis de les consulter ou supprimer depuis les paramètres.
- Ajoute une migration SQLite pour le dictionnaire de reconnaissance et des
  tests couvrant l’apprentissage, les doublons et le reclassement.

- Retire les connecteurs de téléchargement direct fournisseurs non raccordés et
  conserve uniquement l'import par surveillance des dossiers autorisés.
- Retire les fondations d'upload direct Garage61, leur compteur et leurs champs
  SQLite, avec migration automatique des anciennes bases sans perte de setup.
- Supprime CommunityToolkit.Mvvm, l'ancienne interface de copie iRacing et la
  méthode de surveillance qui n'étaient pas utilisées.
- Centralise les fournisseurs, catégories, voitures actuelles et codes de dossiers
  Team, puis partage la résolution des circuits avec le catalogue iRacing local.
- Versionne les migrations SQLite et ajoute des tests de migration et de logique
  d'interface indépendants de WinUI.
- Sécurise les opérations principales de l'interface, active la journalisation
  quotidienne et retire les réglages et indicateurs qui n'avaient aucun effet.
- Retire le modèle métier et le coffre de secrets devenus sans consommateurs,
  ainsi que les anciens statuts et noms XAML inutilisés.

# 1.2.7.26

- Utilise le format `week_X` pour les dossiers de semaine de la copie iRacing Team.

# 0.2.7.25

- Normalise les dossiers fournisseurs de la copie iRacing Team avec les codes GNG, GO, HYMO, SRS, VRS et CDA.

# 0.2.7.24

- Reconnaît `ARX` comme alias de l’Acura ARX-06 GTP.

# 0.2.7.23

- Ajoute la copie vers iRacing Team avec un nom de Team Garage61 persistant et un historique indépendant.
- Ajoute au tableau de bord les copies Team et les sept fournisseurs réellement disponibles.
- Affiche les dix dernières activités en boucle et enregistre les imports et copies iRacing/Team.
- Ajoute un bouton sécurisé pour effacer uniquement l’historique de l’application.

### Ajouté

- Correction du démarrage WinUI, du tableau de bord SQLite et ajout d’un journal de diagnostic expurgé.
- Publication GitHub Actions complète et relançable : compilation, tests, installateur, SHA-256 et notes automatiques.
- Vérification GitHub Releases, téléchargement avec SHA-256, report/ignorance, installation séparée et retour arrière.
- Installateur Windows 0.1.0 versionné, compatible mise à niveau et signature facultative, avec conservation des données locales.
- Suite de tests étendue : classement, empreintes, reprise, fournisseurs simulés, iRacing et Garage61 simulé.
- Coffre-fort Windows pour les secrets, journaux expurgés, chemins et ZIP durcis, réduction des données sensibles et sauvegarde SQLite.
- Aperçu et copie sécurisée des setups validés vers iRacing, avec résolution explicite des conflits.
- Structure initiale de la solution .NET 10 et WinUI 3.
- Séparation des modules métier, infrastructure, fournisseurs et intégrations.
- Protections Git contre l'ajout de secrets et de données locales.
- Projet de tests automatisés.
- Schéma SQLite complet pour les setups et les résultats Garage61.
- Choix persistant du dossier d'archive, demandé uniquement la première fois.
- Surveillance limitée aux téléchargements et applications officielles.
- Interdiction explicite de surveiller le dossier iRacing et protection des setups privés.
- Import de bibliothèques existantes, extraction ZIP sécurisée et classement sans renommage.
- Détection SHA-256 et conservation des collisions sans écrasement.
- Interface Windows sombre en français avec navigation, filtres et confirmations.
- Surveillance persistante avec attente de fin de téléchargement et balayage de reprise.
- Validation et refus individuels ou groupés avec confirmation obligatoire.
- Notes, commentaires et historique détaillé de chaque changement.
# 0.1.7.18

- Reconnaît `RBR` comme abréviation exacte du Red Bull Ring.
- Conserve également les variantes `RBRing`, `RedBullRing`, `Spielberg` et `A1Ring`.

# 0.1.7.17

- Rétablit les filtres de l’onglet « À vérifier ».
- Ajoute la recherche et les filtres fournisseur, catégorie, voiture et circuit.
- Conserve les filtres pendant l’ajout incrémental des nouvelles lignes.

# 0.1.7.5

- Actualise les tableaux ligne par ligne sans réinitialiser la page, les filtres ou le défilement.
- Étend le catalogue des circuits et accepte les abréviations, noms collés et fautes limitées.
- Reconnaît Donington National via `NTL`, ainsi que les variantes `Donington` et `Donnington`.
- Distingue les Corvette Z06 GT3.R, C8.R GTE, C6.R et C7 Daytona Prototype.

# 0.1.6.5

- Applique réellement les fournisseurs et catégories sélectionnés à la synchronisation.
- Enregistre la sélection avant un import manuel ou le démarrage de la surveillance.
- Filtre chaque setup contenu dans les archives ZIP et RAR avant son archivage.

# 0.1.5.5

- Désactive la surveillance automatique par défaut.
- Ignore l’ancienne valeur activée implicitement et exige un nouveau choix volontaire de l’utilisateur.
- Conserve ensuite normalement le choix explicite enregistré dans les paramètres.

# 0.1.5.4

- Ajoute SRS comme fournisseur indépendant, configurable et surveillable séparément.
- Ajoute les alias `M8` pour BMW M8 GTE et `Caddy` pour Cadillac V-Series.R.
- Reconnaît Mosport comme Canadian Tire Motorsport Park.
- Mémorise les fournisseurs et catégories cochés dans la page Synchronisation.
- Ne conserve que les ressources françaises dans l’installateur Windows.

# 0.1.5.3

- Utilise les noms réels des dossiers voiture iRacing dans l’archive et lors de la copie vers iRacing.
- Conserve le format de saison avec séparateur, par exemple `2022_S13`.
- Ajoute les circuits Glen, Mexique, Saint-Pétersbourg et Adelaide.
- Permet d’activer ou désactiver la surveillance automatique, tout en conservant l’import manuel.
- Ajoute les filtres fournisseur, catégorie, saison, voiture et circuit à la copie vers iRacing.
- Applique une Week commune à tous les setups d’une copie groupée.
- Rétablit le circuit dans l’arborescence configurable de copie vers iRacing.

# 0.1.4.3

- Importe automatiquement dans SQLite la liste des circuits et configurations trouvés dans `Documents\iRacing\lapfiles`.
- Utilise ce catalogue pour mieux reconnaître les circuits et actualise les métadonnées des setups déjà enregistrés.
- Ajoute les variantes Porsche Cup (`PCUP`, `992Cup`, `992.2Cup`) et confirme `NSX` comme Acura NSX GT3 Evo 22.

# 0.1.4.2

- Sélection d'une week inconnue avec treize boutons et confirmation obligatoire.
- Démarrage automatique de la surveillance locale avec l'application.
- Redémarrage de la surveillance après l'enregistrement des paramètres.
- Import garanti de tous les fichiers `.sto`, quel que soit leur nom ou la casse de l'extension.
- Prise en charge des numéros de saison positifs sans limite à quatre, comme `25S12` et `27S5`.
- Création des dossiers de copie `2025_S12`, `2027_S5` et équivalents.

# 0.1.4.1

- Arborescence de copie vers iRacing personnalisable depuis les paramètres.
- Ordre modifiable pour Saison, Fournisseur et Week avec aperçu dynamique.
- Conservation obligatoire des dossiers Voiture et Garage 61.
- Enregistrement de l'ordre choisi dans la base locale et restauration de l'ordre par défaut.
- Correction du nombre de fichiers affiché dans la confirmation de copie.
- Masquage du choix de conflit lorsqu'aucun conflit n'existe.

# 0.1.3.1

- Actualisation automatique des onglets Bibliothèque et À vérifier après chaque nouvel import.
- Rechargement systématique des données à l'ouverture de ces deux onglets.
- Reconnaissance de l'alias `NSX` comme Acura NSX GT3 Evo 22, catégorie GT3.
- Actualisation des anciennes entrées non identifiées lors de l'ouverture de la bibliothèque.

# 0.1.3.0

- Copie vers l'arborescence officielle des voitures iRacing, puis `Garage 61/Saison/Fournisseur/Week`.
- Détection automatique des semaines `W01` à `W13` dans les noms de fichiers.
- Demande obligatoire d'une semaine comprise entre 1 et 13 lorsqu'elle est inconnue.
- Blocage de la copie tant qu'une semaine manque et aperçu du chemin final avant confirmation.
- Catalogue étendu aux voitures GT3, GT4, GTE, LMP2, GTP et Porsche Cup sélectionnées.
- Redémarrage automatique de l'application après l'installation d'une mise à jour.

# 0.1.2.5

- Prise en charge sécurisée des archives RAR en plus des fichiers STO et ZIP.
- Réorganisation des archives existantes avec actualisation des chemins SQLite.
- Arborescence simplifiée en `Saison/Circuit/Voiture/Fournisseur`.
- Suppression du type de setup, comme `Race V2`, dans les chemins de dossiers.

# 0.1.2.1

- Suppression des cases de sélection inutiles dans la bibliothèque.
- Filtres alignés avec les colonnes Fichier, Fournisseur, Catégorie, Voiture, Circuit et Statut.
- Réimportation d’un fichier manquant dans l’archive et retour automatique au statut « À vérifier ».
- Libellés de statut rendus plus lisibles.

# 0.1.2.0

- Détection automatique des fichiers supprimés de l'archive.
- Statut « Fichier manquant » et exclusion de ces entrées des statistiques du tableau de bord.
- Retrait manuel et confirmé des entrées manquantes depuis la bibliothèque, sans suppression de fichier.
- Alignement précis des en-têtes et des données du tableau avec les cases de sélection.

# 0.1.1.6

- Alignement du tableau de la bibliothèque sur toute la largeur disponible.
- Actualisation automatique des métadonnées des setups déjà enregistrés.
- Conservation stricte des fichiers originaux et de leurs chemins d’archive.

# 0.1.1.5

- Classement automatique des exemples GO, VRS, HYMO et Grid & Go fournis.
- Reconnaissance des saisons courtes comme `26S3`, des voitures, circuits et variantes Race, Safe et Wet Race.
- Méthode de secours publique lorsque l’API GitHub atteint sa limite de requêtes.

# 0.1.1.3

- Ajout d’un bouton pour effacer la recherche et tous les filtres de la bibliothèque.

# 0.1.1.2

- Ajout de VRS comme quatrième fournisseur indépendant.
- Ajout du dossier surveillé VRS et de sa détection dans les noms de fichiers.
- Alignement des cases de sélection et des colonnes de la bibliothèque.

# 0.1.1.1

- Correction du crash lors du changement de menu après le lancement de la synchronisation.
- Tri compatible SQLite des setups à vérifier, de la bibliothèque et de l’historique.

# 0.1.1

- Ajout du logo voiture et engrenage dans l’application et l’installateur.
- Amélioration du contraste et de la lisibilité du menu de navigation.
- Nouvelle version destinée à valider le mécanisme de mise à jour.
