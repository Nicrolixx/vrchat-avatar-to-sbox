# Suivi des yeux et du visage

Avec le suivi des yeux ou du visage (un casque qui suit les yeux, un capteur de visage, un module webcam...), ton avatar
dans **BoxchatVR** regarde où tu regardes, cligne quand tu clignes et, sur un avatar prévu pour, fait les grimaces que
tu fais. Les autres joueurs le voient aussi. Ça marche avec
[VRCFaceTracking](https://github.com/benaclejames/VRCFaceTracking), le programme que tu utilises peut-être déjà pour
VRChat, et un petit programme qui transmet ses valeurs au jeu : le **BoxchatVR Face Bridge**.

*[English version](face-tracking.md)*

## Ce qu'il faut

- **VRCFaceTracking** avec le module de ton matériel, qui marche comme pour VRChat.
- **BoxchatFaceBridge.exe**, sur la page [Releases](https://github.com/Nicrolixx/vrchat-avatar-to-sbox/releases) (la
  release « BoxchatVR Face Bridge »). Un seul fichier, rien à installer. Windows peut prévenir qu'il ne connaît pas le
  programme : **Informations complémentaires > Exécuter quand même**. Son code est dans [FaceBridge~](../FaceBridge~/README.md).
- **N'importe quel avatar.** Les yeux suivent les tiens sur tous les avatars. La bouche, les joues, les sourcils et le
  reste suivent sur un avatar équipé pour le face tracking dans VRChat (paramètres comme `FT/v2/JawOpen`), exporté avec
  son menu.

## Étapes

1. **Ferme VRChat** : il utilise le même port que le pont.
2. Lance **VRCFaceTracking**. Laisse ses ports OSC tels quels (9000 en sortie, 9001 en entrée).
3. Lance **BoxchatFaceBridge.exe** et laisse sa fenêtre ouverte. En quelques secondes, il affiche
   `VRCFaceTracking: receiving, ... values.`
4. Lance **BoxchatVR** et porte ton avatar. Le pont affiche `Game: connected.`

Le face tracking est activé par défaut. En VR, c'est **Face Tracking** dans les réglages VR du menu.

## Ce que le pont affiche

| Message | Que faire |
| --- | --- |
| `VRCFaceTracking: nothing received yet` | Lance VRCFaceTracking, vérifie que ses ports OSC sont 9000 (sortie) et 9001 (entrée) |
| `VRCFaceTracking: silent` | Il s'est arrêté, ou son module n'envoie plus rien |
| `Game: not connected` | Lance BoxchatVR ; vérifie que Face Tracking est activé dans ses réglages VR |
| `Port 9000 is taken` | VRChat ou un autre programme OSC tourne. Ferme-le, ou donne au pont le port de VRCFaceTracking : `BoxchatFaceBridge.exe --osc-port <port>` |
| `Ports 8443 and 8080 are all taken` | Un autre programme occupe les deux. Ferme-le : le jeu ne peut joindre que ces deux-là |

## Ce que voient les autres

- **Les yeux** : où tu regardes et à quel point ils sont ouverts, sur n'importe quel avatar.
- **Le visage** : les paramètres de face tracking que ton avatar partage dans VRChat, partagés de la même façon. Ceux
  que l'avatar garde en local dans VRChat restent locaux ici aussi.

## Ta vie privée

Le pont n'écoute que ton ordinateur et refuse les pages web. Rien de ton visage ne quitte ton ordinateur, sauf ce que le
jeu envoie aux joueurs autour de toi, comme pour tes mouvements.
