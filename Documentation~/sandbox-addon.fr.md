# Porter son avatar dans le Sandbox normal

Comment porter votre avatar VRChat dans le Sandbox de Facepunch, sur les serveurs qui ont l'addon **VRChat Avatars**.
BoxchatVR prépare l'avatar une fois ; ensuite, vous n'avez plus besoin de le lancer. [English version](sandbox-addon.md).

## Pour les joueurs

1. Mettez d'abord votre avatar dans **BoxchatVR** : [le guide pas à pas](guide.fr.md), jusqu'à **Essayer**. Cela marche
   sur un écran, sans casque.
2. Habillez-le comme vous le voulez dans Sandbox, avec son propre menu (**H**).
3. Dans le menu Avatars de BoxchatVR, sur votre avatar : **Préparer pour le Sandbox normal**. Lisez l'avertissement et
   confirmez.
4. Le jeu affiche où est le fichier et copie ce dossier. Copiez le fichier `.vrcsandbox` dans le dossier
   `data/facepunch/sandbox/avatars`, dans le dossier de s&box (créez le dossier `avatars` s'il n'existe pas).
5. Dans Sandbox, sur un serveur qui a l'addon, ouvrez le menu d'inspection. **VRChat Avatar** est dans la barre du haut :
   choisissez votre avatar. Ses vêtements sont dans le même menu. Sandbox se souvient de votre choix.

Les autres le voient une fois qu'ils l'ont reçu : notre avatar de test, 20 Mo, a mis 7 secondes entre deux jeux sur un
même ordinateur. Par internet, cela dépend de votre connexion.

## Pour les hôtes

Activez l'addon **VRChat Avatars** en lançant votre partie ou votre serveur. Il n'y a rien à régler, et les joueurs qui
rejoignent reçoivent l'addon tout seuls. Les avatars vont de joueur à joueur par la connexion du jeu, jusqu'à 40 Mo
chacun et 3 Mo par seconde pour chaque joueur qui envoie le sien.

## Votre fichier n'est pas chiffré

Dans BoxchatVR, votre avatar est chiffré sur le Workshop. **Ici, il ne l'est pas** : le fichier est votre avatar, allégé,
et les joueurs du serveur le reçoivent. Il n'est pas publié et l'addon ne l'écrit pas sur leur disque, mais quelqu'un qui
veut le garder peut le faire. Ne préparez qu'un avatar que vous avez le droit de partager ainsi, et ne publiez jamais le
fichier.

## Ce qui change par rapport à BoxchatVR

- Le corps a les proportions de l'humain de s&box : bras, jambes et taille sont les siens.
- Seule une partie des cheveux, de la queue et des oreilles bouge (48 os au plus), et personne ne peut les attraper.
- Ce que vous portez au moment de la préparation passe en premier. Les autres tenues suivent tant qu'il y a de la place ;
  la console du jeu liste ce qui a été laissé.
- La bouche suit votre voix et les yeux clignent. Pas de gestes, de curseurs ni de suivi du visage.
- Les options qui ne changent qu'une couleur ou une matière restent comme au moment de la préparation.
- En première personne, vous voyez les mains du personnage de Sandbox. Le corps d'un joueur mort est aussi celui de
  Sandbox.
- Les grandes textures sont réduites.

## En cas de problème

| Ce que vous voyez | Que faire |
| --- | --- |
| Pas de **VRChat Avatar** dans la barre | Le serveur n'a pas l'addon |
| « No avatar yet » | Le fichier n'est pas dans `data/facepunch/sandbox/avatars`, ou ne finit pas par `.vrcsandbox` |
| « prepared for another version » | Préparez de nouveau l'avatar dans un BoxchatVR à jour |
| Quelqu'un a l'apparence du personnage normal | Son avatar est encore en route : le menu indique où il en est |
| Vous ne voulez pas voir les avatars | Décochez **Show other players' avatars** |
