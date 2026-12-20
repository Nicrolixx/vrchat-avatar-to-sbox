# De VRChat à s&box, pas à pas

> **Le jeu BoxchatVR séparé n'est plus en ligne.** Depuis le 20 décembre 2026, BoxchatVR est un addon du Sandbox de
> Facepunch : voir [Porter son avatar dans le Sandbox normal](sandbox-addon.fr.md). Cette page décrit l'ancien jeu,
> pour ceux qui l'ont encore.

Tout ce qu'un joueur fait pour emmener son avatar VRChat dans **BoxchatVR**, le jeu s&box où on le porte, et pour le
partager avec les autres joueurs par le Steam Workshop. Aucune connaissance de s&box n'est nécessaire. Comptez un quart
d'heure la première fois, et deux à trois minutes pour l'export lui-même.

*[English version](guide.md)*

![L'avatar d'exemple dans BoxchatVR](images/hero.png)

## Ce qu'il faut

- **Le projet Unity de votre avatar**, dans l'état où vous l'envoyez sur VRChat : Unity 2022.3 avec le VRChat Avatars
  SDK, et ce que l'avatar utilise (VRCFury, Poiyomi Toon, lilToon...). Rien d'autre à y installer.
- **s&box** sur Steam, et le jeu **BoxchatVR** (cherchez-le dans la liste des jeux de s&box). Un casque VR est
  facultatif : le jeu se joue aussi sur écran, voir [Porter votre avatar sans casque](play-without-a-headset.fr.md).
- **Le droit de partager l'avatar.** Un avatar que vous avez fait est à vous. Un avatar ou des vêtements achetés ont une
  licence : beaucoup interdisent de les mettre en ligne ailleurs, chiffrés ou non. Lisez-la avant de publier.
- Environ trois fois la taille de l'avatar de libre sur le disque pendant l'export. La fenêtre le vérifie.

## 1. Installer l'exporteur dans Unity

Choisissez **une** façon :

| Façon | Comment |
| --- | --- |
| `.unitypackage` (la plus simple) | Téléchargez `VRChatAvatarToSbox-<version>.unitypackage` depuis la page [Releases](https://github.com/Nicrolixx/vrchat-avatar-to-sbox/releases). Dans Unity : **Assets > Import Package > Custom Package**, choisissez le fichier, **Import**. |
| VRChat Creator Companion | Quand la liste sera en ligne : **Settings > Packages > Add Repository** avec `https://nicrolixx.github.io/vrchat-avatar-to-sbox/index.json`, puis ajoutez « VRChat avatar to S&box » à votre projet |
| Package Manager d'Unity | **Window > Package Manager > + > Add package from disk**, puis le `package.json` d'un téléchargement de ce dépôt |

Vérification : un menu **Tools > VRChat to s&box** apparaît dans Unity.

**Mises à jour.** Unity regarde une fois par jour si une version plus récente est sortie, et propose de l'installer : appuyez
sur **Mettre à jour**. Rien n'est installé sans vous. Pour regarder vous-même, ou ne plus regarder chaque jour :
**Tools > VRChat to s&box**. Si vous avez pris le paquet sur le disque avec le Package Manager, téléchargez le nouveau de
la même façon. La version 0.2.0 ne se met pas à jour seule : importez une fois le nouveau `.unitypackage` par-dessus.

## 2. Lancer BoxchatVR une fois

Lancez s&box, puis BoxchatVR. Le jeu crée le dossier où Unity dépose les avatars, et donne son nom à Unity. Vous pouvez
le laisser ouvert ou le fermer.

## 3. Exporter

1. Ouvrez la scène de votre avatar dans Unity.
2. **Tools > VRChat to s&box > Export Avatar**, ou clic droit sur l'avatar dans la hiérarchie > **Export avatar to
   s&box**. La fenêtre trouve l'avatar, sa photo et le jeu. Rien ne change dans votre scène.
   Si la scène contient plusieurs avatars (des variantes du même, par exemple), vérifiez que la liste sous le nom de
   l'avatar montre bien celui que vous voulez.
3. Lisez ce que la fenêtre a remarqué. Le rouge doit être réglé d'abord (le bouton à côté le montre ou le corrige). Le
   jaune et le bleu sont pour information : l'export marche quand même.
4. **Qualité des textures** : commencez par *Légère*. Chaque joueur qui vous voit télécharge votre avatar, et le jeu
   accepte 300 Mo au plus. La taille attendue est écrite sous chaque choix.
5. **Tenues et options** liste le menu de votre avatar. Décochez ce dont vous n'avez pas besoin : ce n'est alors ni
   dans le fichier ni dans le menu en jeu, et le fichier est plus léger.
6. Sous **Où il va**, **BoxchatVR** est sélectionné.
7. Appuyez sur **Exporter**. La barre montre l'étape ; **Annuler** s'arrête proprement et laisse votre projet tel quel.

![La fenêtre d'export avec l'avatar d'exemple](images/unity-window-fr.png)

À la fin, la fenêtre montre la taille, de quoi l'avatar est fait et, sous **Pas tout à fait comme dans VRChat**, chaque
matériau qui n'est qu'approché et ce qu'il a perdu. Appuyez sur **Ouvrir BoxchatVR** ; si s&box est déjà ouvert, la
fenêtre le dit à la place, et le menu des avatars du jeu s'est déjà ouvert sur le vôtre.

![La page de résultat](images/unity-result-fr.png)

L'export travaille sur une copie de votre avatar, construite comme pour une mise en ligne : ce que VRCFury, NDMF et les
autres outils ajoutent y est. Rien n'a encore quitté votre ordinateur.

## 4. L'essayer dans le jeu

1. Dans BoxchatVR, le menu **Avatars** s'ouvre tout seul sur votre avatar. Sinon, ouvrez le menu de spawn (maintenez
   **Q** au clavier, **A** sur la main secondaire en VR), onglet **Avatars**, puis **My avatars**.
2. La carte de votre avatar indique **Ready to publish**. Appuyez sur **Try it (only you see it)**.
3. Passez en troisième personne pour vous regarder, ou ouvrez le menu d'expressions, qui vous montre de face.

![Le menu Avatars avec l'avatar prêt à publier](images/game-avatars-menu.png)

### Tenues, visages et couleurs

Appuyez sur **H** (en VR : l'onglet **Expressions** du menu de la main) pour ouvrir le menu de votre avatar : les mêmes
pages, interrupteurs, curseurs et boutons que dans VRChat. La recherche trouve une entrée où qu'elle soit, l'étoile
l'épingle dans vos favoris, et ce que vous choisissez est retenu quand le créateur de l'avatar l'a prévu. Les autres
joueurs voient chaque changement.

![Le menu d'expressions](images/game-expressions.png)

| Avant | Après deux changements |
| --- | --- |
| ![Avant](images/outfit-before.png) | ![Après](images/outfit-after.png) |

Les gestes des mains changent votre visage comme dans VRChat : avec vos doigts sur les manettes VR, ou au clavier avec
**Maj gauche + F1 à F8** (main gauche) et **Maj droite + F1 à F8** (main droite).

## 5. Le publier, pour que les autres le voient

Faites-le sur l'écran, pas dans le casque : la fenêtre de publication de s&box ne s'affiche pas en VR.

1. Sur la carte de l'avatar, appuyez sur **Publish on the Workshop**, puis **I may share it: publish**.
2. Le jeu chiffre l'avatar (quelques secondes) et ouvre la fenêtre de publication de s&box.
3. Laissez **Unlisted** (non répertorié) : l'élément n'apparaît dans aucune liste sur Steam, mais les joueurs qui vous
   croisent en jeu peuvent le télécharger. Avec « Amis » ou « Privé », les autres risquent de ne pas voir votre avatar.
4. Appuyez sur **Publish To Workshop** et attendez la fin de l'envoi.

Une fois publié, le fichier lisible qu'Unity avait laissé dans le dossier du jeu est supprimé : ce qui est sur Steam est
chiffré. La façon dont cela protège votre avatar est expliquée dans [Sécurité](security.fr.md).

## 6. Le porter

Choisissez la carte sous **My avatars** et appuyez sur **Wear**. Le choix est gardé pour vos prochaines parties. Les
joueurs autour de vous n'ont besoin que du jeu : le leur demande la clé au vôtre, télécharge le fichier depuis Steam et
affiche votre avatar. En attendant, et si quelque chose échoue, ils voient le corps par défaut.

## Le changer plus tard

- **Mettre à jour** : modifiez l'avatar dans Unity, exportez-le à nouveau **sous le même nom**, puis appuyez sur sa
  carte sur **I may share it: publish the update**. Chaque version a une nouvelle clé.
- **L'alléger** : exportez-le à nouveau avec moins de tenues ou des textures plus légères, et publiez la mise à jour.
- **Le supprimer** : **Delete** sur la carte efface la clé et les fichiers locaux de votre ordinateur. L'élément sur
  Steam se supprime depuis sa page du Steam Workshop.
- **Un autre ordinateur** : la clé est dans un seul fichier, `avatars/workshop/mine.json` dans le dossier de données du
  jeu. Gardez-en une copie en lieu sûr, et ne le partagez jamais. Sans lui, exportez l'avatar à nouveau et publiez-le
  comme un nouveau.

## Quand quelque chose ne va pas

| Message ou symptôme | Que faire |
| --- | --- |
| La fenêtre ne trouve pas BoxchatVR | Lancez le jeu une fois, puis **Chercher à nouveau**. Ou choisissez à la main le dossier `avatars/import` du jeu |
| L'avatar est trop lourd | Textures plus légères, moins de tenues : la fenêtre montre la taille attendue |
| Une partie est différente de VRChat | Lisez **Pas tout à fait comme dans VRChat** sur la page de résultat. AudioLink, les effets qui lisent l'écran et quelques réglages rares de Poiyomi ne sont pas convertis |
| `its key is not on this machine` | L'avatar a été publié depuis un autre ordinateur, ou `mine.json` a été perdu. Publiez-le à nouveau |
| `the game of the player who wears it did not give its key` | Le joueur est parti, a changé d'avatar, ou n'a pas répondu en 30 secondes. Le jeu réessaie tout seul |
| `is not there: its owner deleted it, or keeps it private` | Mettez la visibilité de l'élément sur Steam en **Unlisted** |
| Les autres voient le corps par défaut | Ils le téléchargent peut-être encore : un gros avatar prend du temps. Des textures plus légères aident |

Plus de cas dans [Troubleshooting](troubleshooting.md) (en anglais). Si vous êtes bloqué, ouvrez une
[issue](https://github.com/Nicrolixx/vrchat-avatar-to-sbox/issues) avec le rapport que donne la fenêtre (**Rapport
complet**, sur la page de résultat).

## Ce qui n'est pas converti

- **Le contenu pour adultes** (systèmes de pénétration comme SPS, TPS et DPS, et ce qui est nommé ainsi) est toujours
  laissé de côté, sans option pour l'inclure. Les règles de Steam s'appliquent au Workshop.
- Poses, emotes et danses : c'est le jeu qui anime le corps.
- AudioLink, sources audio, particules, lumières, Udon, matériel de suivi du visage.
- Les optimiseurs d'avatar sont désactivés, sauf si vous les demandez sous **Avancé** : ils réécrivent les matériaux
  d'une façon qui les cache à la conversion.

La liste complète, propriété par propriété, est dans la [Conversion reference](conversion-reference.md) et
[Toggles, gestures and expressions](expressions.md) (en anglais).
