# Suivi des yeux et du visage

> **Le jeu BoxchatVR séparé n'est plus en ligne.** Depuis le 20 décembre 2026, BoxchatVR est un addon du Sandbox de
> Facepunch : voir [Porter son avatar dans le Sandbox normal](sandbox-addon.fr.md). Cette page décrit l'ancien jeu,
> pour ceux qui l'ont encore.

Avec le suivi des yeux ou du visage (un casque qui suit les yeux, un capteur de visage, un module webcam...), ton avatar
dans **BoxchatVR** regarde où tu regardes, cligne quand tu clignes et, sur un avatar prévu pour, fait les grimaces que
tu fais. Les autres joueurs le voient aussi. Un petit programme transmet le suivi au jeu : le **BoxchatVR Face Bridge**.
Il le prend dans [VRCFaceTracking](https://github.com/benaclejames/VRCFaceTracking), le programme que tu utilises
peut-être déjà pour VRChat, ou, sans lui, dans Steam Link sur un Meta Quest Pro et dans les programmes qui envoient
l'OSC de suivi des yeux de VRChat.

*[English version](face-tracking.md)*

## Ce qu'il faut

- **BoxchatFaceBridge.exe**, sur la page [Releases](https://github.com/Nicrolixx/vrchat-avatar-to-sbox/releases) (la
  release « BoxchatVR Face Bridge »). Un seul fichier, rien à installer. Windows peut prévenir qu'il ne connaît pas le
  programme : **Informations complémentaires > Exécuter quand même**. Son code est dans [FaceBridge~](../FaceBridge~/README.md).
- **Ton suivi**, comme pour VRChat : voir [ton casque](#ton-casque) plus bas. VRCFaceTracking 5.1 ou plus récent marche
  avec tous les casques pour lesquels il a un module.
- **N'importe quel avatar.** Les yeux suivent les tiens sur tous les avatars. La bouche, les joues, les sourcils et le
  reste suivent sur un avatar équipé pour le face tracking dans VRChat (paramètres comme `FT/v2/JawOpen`), exporté avec
  son menu.

## Étapes

1. **Ferme VRChat** : il utilise le même port que le pont.
2. Lance ton suivi : **VRCFaceTracking**, avec ses ports OSC tels quels (9000 en sortie, 9001 en entrée), ou l'OSC de
   Steam Link (voir [Meta Quest Pro](#meta-quest-pro)).
3. Lance **BoxchatFaceBridge.exe** et laisse sa fenêtre ouverte. En quelques secondes, il affiche
   `Tracking: receiving from VRCFaceTracking, ... values.` (ou `from Steam Link`...).
4. Lance **BoxchatVR** et porte ton avatar. Le pont affiche `Game: connected.`

Le face tracking est activé par défaut. En VR, c'est **Face Tracking** dans les réglages VR du menu.

## Ton casque

### Meta Quest Pro

Deux façons, au choix :

- **Steam Link, sans VRCFaceTracking** (yeux et visage). Dans Steam Link, affiche les **paramètres avancés**, puis
  active **Enable OSC**, **Share eye tracking data** et **Share face tracking data**, et laisse l'**OSC Output Port** sur
  **9015 (Custom)**, ou sur 9000 (VRChat). Le pont écoute les deux et affiche `receiving from Steam Link`.
- **VRCFaceTracking**, avec le module de la façon dont ton Quest Pro se connecte, depuis son Module Registry : Quest Link
  ou Air Link, Virtual Desktop, ALVR, ou Steam Link (le module LinkFT). Avec LinkFT, VRCFaceTracking écoute lui-même le
  port 9015 : le pont affiche `Port 9015 is taken` et lit VRCFaceTracking, c'est normal.

Avec **ALVR** sans VRCFaceTracking, règle son face tracking sur **VRChat Eye OSC** : les yeux suivent, le visage non
(cette sortie ne transporte que les yeux).

### HTC Vive (Vive Pro Eye, Vive Facial Tracker, Focus 3, XR Elite, Focus Vision)

Par **VRCFaceTracking** : installe le module de ton casque depuis son Module Registry (SRanipal pour le Vive Pro Eye et
le Vive Facial Tracker, avec le runtime SRanipal de VIVE lancé ; pour un Focus 3, un XR Elite ou un Focus Vision en
streaming vers le PC, le module que le logiciel de streaming de VIVE indique pour VRChat). Quand les yeux et le visage
bougent dans VRCFaceTracking, ils bougent dans le jeu.

### Autres casques

Tout casque ou capteur qui a un module VRCFaceTracking (Pico, Varjo, Bigscreen Beyond, webcams...) marche de la même
façon. Un programme qui envoie l'OSC de suivi des yeux de VRChat (`/tracking/eye/...`) ou de suivi du visage
(`/tracking/face/v1`) sur le port 9000 marche sans VRCFaceTracking.

Sans VRCFaceTracking, le pont envoie les paramètres que VRCFaceTracking enverrait, avec les mêmes formules : un avatar
fait pour les paramètres actuels de VRCFaceTracking (`v2/...`) marche. Un avatar plus ancien, fait pour ses premiers
paramètres (`LeftEyeLid`, `JawOpenApe`...), a besoin de VRCFaceTracking.

## Ce que le pont affiche

| Message | Que faire |
| --- | --- |
| `Tracking: nothing received yet` | Lance VRCFaceTracking (ports OSC 9000 en sortie, 9001 en entrée), ou active l'OSC de Steam Link |
| `Tracking: silent` | Il s'est arrêté, ou son module n'envoie plus rien |
| `Tracking: receiving, but no eyes or face in it` | Quelque chose arrive, mais sans suivi : vérifie le module, ou les réglages « Share » de Steam Link |
| `Game: not connected` | Lance BoxchatVR ; vérifie que Face Tracking est activé dans ses réglages VR |
| `Port 9000 is taken` | VRChat ou un autre programme OSC tourne. Ferme-le, ou donne au pont le port où VRCFaceTracking envoie : `BoxchatFaceBridge.exe --osc-port <port>` |
| `Port 9015 is taken` | Le module Steam Link de VRCFaceTracking l'occupe : Steam Link passe par VRCFaceTracking, rien à faire |
| `Ports 8443 and 8080 are all taken` | Un autre programme occupe les deux. Ferme-le : le jeu ne peut joindre que ces deux-là |

Quand VRCFaceTracking et Steam Link envoient tous les deux, VRCFaceTracking gagne.

## Ce que voient les autres

- **Les yeux** : où tu regardes et à quel point ils sont ouverts, sur n'importe quel avatar.
- **Le visage** : les paramètres de face tracking que ton avatar partage dans VRChat, partagés de la même façon. Ceux
  que l'avatar garde en local dans VRChat restent locaux ici aussi.

## Ta vie privée

Le pont n'écoute que ton ordinateur et refuse les pages web. Rien de ton visage ne quitte ton ordinateur, sauf ce que le
jeu envoie aux joueurs autour de toi, comme pour tes mouvements.
