# Porter son avatar dans le Sandbox normal

Comment porter votre avatar VRChat dans le Sandbox de Facepunch, sur les serveurs qui ont l'addon **[VRChat Avatars](https://steamcommunity.com/sharedfiles/filedetails/?id=3859809368)**.
La fenêtre Unity prépare l'avatar ; aucun autre jeu n'est nécessaire. [English version](sandbox-addon.md).

## Pour les joueurs

1. Importez l'exporteur dans le projet Unity de votre avatar, comme à l'étape 1 du [guide pas à pas](guide.fr.md) :
   vous n'avez pas besoin de BoxchatVR.
2. Dans **Tools > VRChat to s&box > Export Avatar**, choisissez **Sandbox (VRChat Avatars addon)** comme jeu, puis appuyez
   sur **Exporter**. L'avatar part dans la tenue avec laquelle il commence. S'il manque quelque chose que vous voulez, la
   page de résultat le dit : décochez d'autres tenues dans **Tenues et options** et exportez à nouveau.
3. Dans Sandbox, sur un serveur qui a l'addon, ouvrez le menu d'inspection. **VRChat Avatar** est dans la barre du haut :
   choisissez votre avatar. Ses vêtements sont dans le même menu. Sandbox se souvient de votre choix.

Si votre avatar est déjà dans **BoxchatVR**, son menu Avatars peut aussi le préparer, habillé comme vous l'y portez :
appuyez sur **Préparer pour le Sandbox normal**, puis copiez le fichier `.vrcsandbox` dans le dossier
`data/facepunch/sandbox/avatars` du dossier de s&box (créez le dossier `avatars` s'il n'existe pas).

Les autres le voient une fois qu'ils l'ont reçu : notre avatar de test, 20 Mo, a mis 7 secondes entre deux jeux sur un
même ordinateur. Par internet, cela dépend de votre connexion.

## Pour les hôtes

Activez l'addon **VRChat Avatars** en lançant votre partie ou votre serveur. Il n'y a rien à régler, et les joueurs qui
rejoignent reçoivent l'addon tout seuls. Les avatars vont de joueur à joueur par la connexion du jeu, jusqu'à 40 Mo
chacun et 3 Mo par seconde pour chaque joueur qui envoie le sien.

## En VR

**Pas encore essayé avec un casque** : c'est fait et testé avec des mouvements inventés. Lancez Sandbox en VR
(`sbox.exe -vr +game facepunch.sandbox`) et rejoignez un serveur qui a l'addon. Vous voyez par le casque, vos mains sont
les manettes, et les autres voient bouger votre tête et vos mains, avec ou sans avatar.

| Commande | Effet |
| --- | --- |
| Joystick gauche | Marcher là où vous regardez ; cliquez-le pour courir. Dans un véhicule, conduire |
| Joystick droit | Gauche et droite : tourner de 45 degrés. Haut : sauter. Bas : s'accroupir |
| Gâchette droite, B | Tirer, deuxième action. Le trait montre où vous visez |
| A droit, poignée droite | Recharger, utiliser |
| A gauche, B gauche | Arme suivante, parler |
| Gâchette gauche | Annuler |
| Les deux joysticks cliqués | Voler (noclip) |
| Joystick gauche cliqué sur un siège | Remettre la tête à sa place |

S'accroupir pour de vrai marche aussi. Les menus, le score et le chat restent sur l'écran : choisissez-y votre avatar, à
la souris et au clavier. Il n'y a ni doigts, ni mode gaucher, ni réglages ; la VR complète est dans BoxchatVR.

## Votre fichier n'est pas chiffré

Dans BoxchatVR, votre avatar est chiffré sur le Workshop. **Ici, il ne l'est pas** : le fichier est votre avatar, allégé,
et les joueurs du serveur le reçoivent. Il n'est pas publié et l'addon ne l'écrit pas sur leur disque, mais quelqu'un qui
veut le garder peut le faire. Ne préparez qu'un avatar que vous avez le droit de partager ainsi, et ne publiez jamais le
fichier.

## Ce qui change par rapport à BoxchatVR

- Le corps a les proportions de l'humain de s&box : bras, jambes et taille sont les siens.
- Seule une partie des cheveux, de la queue et des oreilles bouge (48 os au plus), et personne ne peut les attraper.
- Ce que l'avatar porte au moment de la préparation passe en premier. Les autres tenues suivent tant qu'il y a de la
  place : la page de résultat dans Unity, ou la console du jeu, liste ce qui a été laissé.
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
| « prepared for another version » | Exportez de nouveau l'avatar avec un exporteur à jour (ou BoxchatVR) |
| Quelqu'un a l'apparence du personnage normal | Son avatar est encore en route : le menu indique où il en est |
| En VR, les autres voient vos bras le long du corps | Un autre addon pose les bras : « Gibs » le fait. Désactivez-le sur le serveur |
| Vous ne voulez pas voir les avatars | Décochez **Show other players' avatars** |
