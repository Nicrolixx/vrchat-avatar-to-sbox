# Porter votre avatar VRChat sans casque VR

> **Le jeu BoxchatVR séparé n'est plus en ligne.** Depuis le 20 décembre 2026, BoxchatVR est un addon du Sandbox de
> Facepunch : voir [Porter son avatar dans le Sandbox normal](sandbox-addon.fr.md). Cette page décrit l'ancien jeu,
> pour ceux qui l'ont encore.

**BoxchatVR**, c'est le Sandbox de s&box avec les avatars VRChat. Malgré son nom, il n'a pas besoin d'un casque : lancé
normalement, il se joue sur votre écran, au clavier et à la souris. Vous gardez votre avatar avec ses tenues, son menu
et ses PhysBones, et vous êtes dans les mêmes parties que les joueurs en VR.

*[English version](play-without-a-headset.md)*

![Un avatar porté sur écran, avec son menu ouvert](images/game-expressions.png)

## En bref

| | |
| --- | --- |
| **1** | Lancez **s&box** depuis Steam, cherchez **BoxchatVR** dans sa liste de jeux et lancez-le |
| **2** | Dans Unity, [exportez votre avatar](guide.fr.md#3-exporter) (un quart d'heure la première fois) |
| **3** | Dans le jeu, maintenez **Q**, ouvrez l'onglet **Avatars** (le cintre), puis **Mes avatars** |
| **4** | Choisissez votre avatar et appuyez sur **Essayer (vous seul le voyez)** |
| **5** | Appuyez sur **B** pour vous voir, sur **H** pour vos tenues et vos expressions |
| **6** | Pour le montrer aux autres : **Publier sur le Workshop**, puis **Porter** |

## 1. Lancer le jeu sur votre écran

Lancez s&box comme d'habitude et choisissez BoxchatVR. Il n'y a rien à régler.

Si vous jouez aussi en VR, retirez d'abord `-vr` des options de lancement de s&box (Steam : clic droit sur s&box >
**Propriétés** > **Options de lancement**). Avec `-vr` et un casque branché, le jeu s'ouvre dans le casque.

Lancez le jeu une fois **avant** d'exporter : c'est ce qui crée le dossier où Unity dépose votre avatar.

## 2. Amener votre avatar

Cette partie est la même avec ou sans casque. Suivez le [guide pas à pas](guide.fr.md), de l'installation de
l'exporteur dans Unity jusqu'à l'export. Il vous faut le projet Unity de votre avatar. Un avatar que vous pouvez
seulement porter dans VRChat, sans son projet, ne peut pas être exporté.

À la fin de l'export, appuyez sur le bouton qui ouvre BoxchatVR. Le menu Avatars s'ouvre sur votre avatar.

## 3. L'essayer, puis le publier

![Le menu Avatars, ici en anglais](images/game-avatars-menu.png)

- **Essayer (vous seul le voyez)** vous met l'avatar tout de suite. Rien n'est envoyé.
- **Publier sur le Workshop** permet aux autres de le voir. Le fichier est d'abord chiffré. Dans la fenêtre de s&box,
  laissez **Unlisted** et appuyez sur **Publish To Workshop**.
- **Porter**, sur la carte de l'avatar publié, vous le met. Le choix est gardé pour vos prochaines parties.

Ne publiez qu'un avatar que vous avez le droit de partager. [Comment votre avatar est protégé](security.fr.md)

## 4. Les touches à connaître

| Touche | Ce qu'elle fait |
| --- | --- |
| **B** | Troisième personne, pour voir votre avatar. Appuyez encore pour revenir |
| **H** | Le menu de votre avatar : tenues, couleurs, expressions. Une image en haut vous montre de face |
| **Maj gauche + F1 à F8** | Les gestes de la main gauche, qui changent votre visage comme dans VRChat |
| **Maj droite + F1 à F8** | La même chose pour la main droite |
| **Q** (maintenir) | Menu d'apparition : objets, outils et onglet Avatars |
| **X** (maintenir) | Parler. Les lèvres de votre avatar suivent votre voix |
| **Entrée** | Écrire dans le chat |
| **V** | Voler |
| **Échap** | Menu principal |

F1 à F8 sont, dans l'ordre : neutre, poing, main ouverte, index pointé, victoire, rock, pistolet, pouce levé. Un geste
reste jusqu'au suivant : F1 revient au neutre.

Toutes les touches se changent dans **Échap > Réglages > Touches et boutons**.

## 5. Jouer avec les autres

- **Inviter des amis** : **Échap > Social > Inviter des amis**.
- **Rejoindre une partie** : **Échap > Mondes**, sous **Autres parties de BoxchatVR**.

Les joueurs en VR et sur écran peuvent être dans la même partie. Les autres n'ont rien d'autre à installer que
BoxchatVR pour voir votre avatar. Il apparaît quand leur jeu l'a téléchargé, ce qui peut prendre un moment s'il est
lourd.

## Ce qui change sans casque

- Vos bras et votre corps suivent les animations du jeu, pas vos propres mouvements.
- En première personne, vous voyez les bras du personnage de s&box. Votre avatar se voit en troisième personne, et chez
  les autres.
- Les armes faites pour être manipulées en VR sont grisées dans le menu d'apparition. Celles du Sandbox sont là.

## Questions

**Puis-je utiliser mon avatar dans le Sandbox normal, ou dans un autre jeu s&box ?**
Dans le Sandbox normal, oui, en version allégée et sur les serveurs qui ont l'addon **BoxchatVR** :
[Porter son avatar dans le Sandbox normal](sandbox-addon.fr.md). Un autre jeu peut accepter ces avatars si son
développeur l'ajoute : [le moteur d'avatar pour s&box](sbox-runtime.md) (en anglais).

**Personne ne voit mon avatar.**
Vérifiez qu'il est publié et que vous avez appuyé sur **Porter**, pas seulement sur **Essayer**. Sur Steam, l'objet doit
être **Unlisted** (non répertorié) ou public.

**Le jeu s'ouvre dans mon casque.**
Retirez `-vr` des options de lancement de s&box, voir [plus haut](#1-lancer-le-jeu-sur-votre-écran).

**Le jeu ne démarre pas : `Couldn't install Workshop item`.**
Steam ne l'a pas téléchargé. Redémarrez Steam et réessayez. Si ça ne suffit pas, videz le cache de téléchargement dans
**Paramètres > Téléchargements** de Steam ; Steam redémarre et peut demander de vous reconnecter.

**Autre chose ne va pas.**
Voir [Quand quelque chose ne va pas](guide.fr.md#quand-quelque-chose-ne-va-pas) et [Troubleshooting](troubleshooting.md) (en anglais).
