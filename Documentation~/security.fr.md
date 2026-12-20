# Comment votre avatar est protégé

> **Le jeu BoxchatVR séparé n'est plus en ligne.** Depuis le 20 décembre 2026, BoxchatVR est un addon du Sandbox de
> Facepunch : voir [Porter son avatar dans le Sandbox normal](sandbox-addon.fr.md). Cette page décrit l'ancien jeu,
> pour ceux qui l'ont encore.

Ce qui arrive à votre avatar, d'Unity jusqu'à l'écran des autres joueurs, ce qui empêche qu'on vous le prenne et,
honnêtement, ce que rien ne peut empêcher. Cette page décrit BoxchatVR avec la version 0.2.0 de l'exporteur. Le code
est ouvert : l'exporteur ici, la cryptographie du jeu dans son `VrcCrypto.cs`.

*[English version](security.md)*

## En bref

- L'export reste sur votre ordinateur. Rien n'est envoyé tant que vous n'appuyez pas sur Publier dans le jeu.
- Ce qui va sur le Steam Workshop est **chiffré**. La clé n'est jamais dans l'élément du Workshop : elle reste dans
  votre jeu.
- Votre jeu ne donne la clé qu'aux joueurs qui sont dans la même partie que vous, pendant que vous portez l'avatar, et
  scellée pour chacun d'eux.
- Vous seul pouvez porter votre avatar : un autre joueur qui porte votre élément n'est montré à personne.
- Comme dans VRChat, un avatar qu'un ordinateur affiche est dans la mémoire de cet ordinateur. Un tricheur déterminé qui
  vous croise peut en garder une copie. Le chiffrement arrête le vol facile et le téléchargement en masse, pas cela.

## Étape par étape

### 1. Dans Unity : une copie, dépouillée

L'exporteur travaille sur une copie de votre avatar et écrit un seul fichier, un *bundle*. Dedans, les os s'appellent
`b0`, `b1`..., les blend shapes `m0`, `m1`..., les matériaux et les maillages sont des numéros : aucun nom de votre
projet Unity, aucun chemin, aucun nom d'utilisateur. Le seul nom gardé est le nom affiché de l'avatar. Les systèmes pour
adultes ne sont jamais exportés.

Ce fichier est déposé dans le dossier de BoxchatVR, sur votre propre disque (`avatars/import/`). Il est **lisible** :
quelqu'un qui a accès à votre ordinateur pourrait le copier. Il ne quitte pas votre ordinateur.

### 2. La publication : chiffré avant de partir

Quand vous appuyez sur **Publish on the Workshop**, le jeu :

1. vérifie le bundle comme le fera le jeu de chaque autre joueur ;
2. crée une **clé aléatoire de 256 bits** pour cette version de l'avatar ;
3. chiffre le bundle avec **ChaCha20**, par morceaux de 1 Mio, chaque morceau suivi d'une étiquette **HMAC-SHA256** (un
   fichier modifié ou abîmé est refusé, morceau par morceau) ;
4. enregistre la clé dans `avatars/workshop/mine.json` sur votre ordinateur, et nulle part ailleurs ;
5. confie le fichier chiffré à la fenêtre de publication de s&box. C'est vous qui appuyez sur le bouton.

Une fois que Steam l'a, le bundle lisible est supprimé du dossier d'import. Steam, et tous ceux qui téléchargent
l'élément, n'ont jamais que le fichier chiffré. Chaque mise à jour a une nouvelle clé.

Le Steam Workshop publie chaque fichier d'un élément, description comprise. C'est pour cela que la clé n'est
**jamais** mise dans l'élément.

### 3. Le porter : la clé va aux joueurs autour de vous, un par un

Quand vous portez l'avatar, votre jeu dit aux autres quel élément et quelle version vous portez. Aucune clé dans ce
message.

Chaque joueur qui veut vous voir demande alors la clé à **votre** jeu :

1. Chaque jeu crée une nouvelle paire de clés **X25519** à chaque session. Le joueur qui demande vous envoie sa clé
   publique.
2. Votre jeu vérifie qu'on lui demande ce que vous portez maintenant, et ne répond qu'à ce joueur-là.
3. La clé de l'avatar voyage **scellée** pour lui : chiffrée avec une clé dérivée (**HKDF-SHA256**) de vos deux paires
   de clés, et liée à l'élément, à la version et aux SteamID des deux joueurs. Une copie du message ne sert à personne
   d'autre.
4. Votre jeu répond à chaque joueur au plus une fois par seconde. Les clés reçues ne restent qu'en mémoire, et sont
   redemandées à la session suivante.

Les messages passent par l'hôte de la partie, qui ne peut lire ni l'un ni l'autre.

### 4. Chez les autres : des vérifications avant d'afficher quoi que ce soit

Avant de télécharger quoi que ce soit, le jeu de l'autre joueur vérifie l'élément du Workshop :

- ce doit être un élément de type avatar, non retiré par Steam, pas plus gros que sa limite (300 Mo par défaut) ;
- il doit **appartenir au SteamID du joueur qui le porte**. Quelqu'un qui porte un élément qui n'est pas le sien est
  montré avec le corps par défaut, à tout le monde ;
- son fichier chiffré doit porter la version annoncée.

Le fichier est ensuite déchiffré et lu en arrière-plan, vérifié à nouveau (chaque nombre, taille et compte qu'il
contient est validé, et un fichier abîmé est refusé au lieu de casser le jeu), puis construit en mémoire. **Rien de
lisible n'est écrit sur leur disque** : ce que Steam y garde, c'est le fichier chiffré.

## Ce que cela protège, et ce que cela ne protège pas

| Menace | Protégé ? |
| --- | --- |
| Quelqu'un télécharge l'élément du Workshop, ou le trouve sur un disque | **Oui** : chiffré, et la clé n'y est pas |
| Quelqu'un télécharge tous les avatars du Workshop d'un coup | **Oui** : chaque clé doit être demandée à son porteur, en jeu, une par une |
| Quelqu'un porte votre avatar comme le sien | **Oui** : l'élément doit appartenir au porteur. Un jeu modifié ne peut que se le montrer à lui-même |
| Quelqu'un copie le message de la clé sur le réseau | **Oui** : scellé pour un seul joueur |
| Un fichier modifié ou corrompu | **Oui** : chaque morceau est authentifié, et le contenu est validé |
| Un joueur avec un jeu modifié, qui vous croise | **Non** : son jeu doit déchiffrer votre avatar pour l'afficher, il peut donc garder la clé ou l'avatar. C'est pareil dans VRChat et dans tous les jeux |
| Retirer le droit de le voir | **En partie** : publier une nouvelle version change la clé. Qui avait déjà l'ancienne clé et l'ancien fichier les garde |
| Un hôte qui fait tourner un jeu modifié | **En partie** : il pourrait se placer entre deux joueurs, qui n'ont pas d'autre moyen de connaître la clé de l'autre. Il y gagne peu : en tant que joueur, il vous voit de toute façon |
| Retrouver quel joueur a fait fuiter une copie | **Non** sur le Workshop (tout le monde a le même fichier). Le serveur d'avatars, en option, marque chaque copie |

**Le Sandbox normal, c'est différent.** Le fichier que l'exporteur prépare pour [l'addon BoxchatVR](sandbox-addon.fr.md)
n'est pas chiffré, et va aux joueurs du serveur. Il n'est créé que si vous le demandez.

## Ce que vous pouvez faire

- **Ne publiez que ce que vous avez le droit de partager.** C'est la licence de ce que vous avez acheté qui décide, pas
  le chiffrement.
- Gardez `avatars/workshop/mine.json` en lieu sûr et privé. Quiconque l'a peut ouvrir vos versions publiées.
- Laissez l'élément en **Unlisted** : il n'apparaît dans aucune liste.
- Les joueurs choisissent de qui ils voient les avatars (dans les réglages : tout le monde, les amis,
  personne) et peuvent cacher l'avatar d'un joueur depuis le menu Avatars. Le bouton de signalement de Steam marche sur
  l'élément.
- Supprimez l'export lisible de `avatars/import/` si vous changez d'avis avant de publier : le jeu le supprime lui-même
  une fois l'avatar publié.

## Pour les groupes : le serveur d'avatars

En option, un groupe peut héberger un serveur d'avatars au lieu d'utiliser le Workshop. Les envois y sont stockés
chiffrés, chaque joueur reçoit sa propre copie chiffrée portant une marque invisible qui l'identifie, et les avatars
peuvent être privés, signalés, retirés, avec un accès révoqué au démarrage suivant. Voir
[Avatar servers](avatar-server.md) (en anglais).
