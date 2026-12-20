using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEditor;
using UnityEngine;

namespace VRChatToSbox
{
    /// <summary>
    /// Every word the window says, in English and in French, in one table. The language is the system's until the person
    /// picks one. Reports and logs stay in English, so that they can be shown to anyone who helps.
    /// </summary>
    internal static class Texts
    {
        public const string English = "en";
        public const string French = "fr";

        private const string Pref = "VRChatToSbox.Language";

        public static string Language
        {
            get
            {
                // A report of the command line is read by a program or sent to someone
                if ( Application.isBatchMode ) return English;

                var picked = EditorPrefs.GetString( Pref, "" );
                if ( picked == English || picked == French ) return picked;
                return Application.systemLanguage == SystemLanguage.French ? French : English;
            }
            set => EditorPrefs.SetString( Pref, value ?? "" );
        }

        public static string Get( string key, params object[] values ) => In( Language, key, values );

        /// <summary>The words of a key in one language. A key that has none is returned as it is, which shows.</summary>
        public static string In( string language, string key, params object[] values )
        {
            if ( !Table.TryGetValue( key, out var words ) ) return key;
            var text = words[language == French ? 1 : 0];
            return values.Length == 0 ? text : string.Format( CultureInfo.InvariantCulture, text, values );
        }

        /// <summary>The words of a key, or null when it has none.</summary>
        public static string Find( string key ) => Table.ContainsKey( key ) ? Get( key ) : null;

        public static IEnumerable<string> Keys => Table.Keys;

        private static CultureInfo Culture => CultureInfo.GetCultureInfo( Language == French ? "fr-FR" : "en-US" );

        public static string Number( long number ) => number.ToString( "N0", Culture );

        public static string Size( long bytes )
        {
            var megabytes = bytes / 1048576.0;
            var unit = Language == French ? " Mo" : " MB";
            if ( megabytes >= 1024 ) return ( megabytes / 1024 ).ToString( "0.0", Culture ) + ( Language == French ? " Go" : " GB" );
            return megabytes.ToString( megabytes < 10 ? "0.0" : "0", Culture ) + unit;
        }

        private static readonly Dictionary<string, string[]> Table = Read( new[]
        {
            // -------------------------------------------------------------------------------------------- The window
            "help", "Help", "Aide",
            "cancel", "Cancel", "Annuler",
            "browse", "Browse...", "Parcourir...",
            "refresh", "Refresh", "Actualiser",

            "welcome.title", "Bring your VRChat avatar to s&box", "Emmenez votre avatar VRChat dans s&box",
            "welcome.1", "Open the scene of your avatar: this window finds it by itself.", "Ouvrez la scène de votre avatar : cette fenêtre le trouve toute seule.",
            "welcome.2", "Press Export. Your avatar and your project are not changed: everything happens on a copy.", "Appuyez sur Exporter. Votre avatar et votre projet ne sont pas modifiés : tout se passe sur une copie.",
            "welcome.3", "Open the game. Your avatar waits there: try it, then publish it if you like.", "Ouvrez le jeu. Votre avatar vous y attend : essayez-le, puis publiez-le si vous le voulez.",
            "welcome.start", "Start", "Commencer",

            "step.avatar", "Your avatar", "Votre avatar",
            "step.content", "What is exported", "Ce qui est exporté",
            "step.place", "Where it goes", "Où il va",

            "avatar.field", "The avatar, from the open scene. You can drop it here.", "L'avatar, depuis la scène ouverte. Vous pouvez le déposer ici.",
            "avatar.several", "{0} avatars in the open scene:", "{0} avatars dans la scène ouverte :",
            "avatar.pick", "Pick one", "Choisissez-en un",
            "avatar.hidden", "{0} (hidden)", "{0} (masqué)",
            "avatar.use_selection", "Use the selected object", "Utiliser l'objet sélectionné",
            "avatar.numbers", "{0} triangles\n{1} materials, {2} textures\n{3} PhysBones", "{0} triangles\n{1} matériaux, {2} textures\n{3} PhysBones",

            "picture.hint", "Drag to turn the avatar. Games show this picture in their menus. The final one is taken during the export, in the outfit the avatar loads with.", "Glissez pour tourner l'avatar. Les jeux montrent cette image dans leurs menus. L'image finale est prise pendant l'export, dans la tenue que l'avatar porte au chargement.",
            "picture.none", "No picture", "Pas d'image",
            "picture.no_avatar", "Drop your avatar here", "Déposez votre avatar ici",
            "picture.whole", "Full", "Entier",
            "picture.bust", "Bust", "Buste",
            "picture.file", "Use an image...", "Choisir une image...",
            "picture.avatar", "Picture of the avatar", "Photo de l'avatar",
            "picture.images", "Images", "Images",
            "picture.unreadable", "This image could not be read. Choose a PNG or JPEG file.", "Cette image n'a pas pu être lue. Choisissez un fichier PNG ou JPEG.",
            "picture.use", "Use this picture", "Utiliser cette image",
            "picture.used", "Picture saved", "Image enregistrée",

            "quality", "Texture quality", "Qualité des textures",
            "quality.light", "Light", "Légère",
            "quality.standard", "Standard", "Standard",
            "quality.high", "High", "Haute",
            "quality.light.hint", "Textures of {0} pixels at most. Quick to download, a little soft up close.", "Textures de {0} pixels au plus. Rapide à télécharger, un peu flou de près.",
            "quality.standard.hint", "Textures of {0} pixels at most. Right for most avatars.", "Textures de {0} pixels au plus. Convient à la plupart des avatars.",
            "quality.high.hint", "Textures of {0} pixels at most. The sharpest, and long to download for the others.", "Textures de {0} pixels au plus. Le plus net, mais long à télécharger pour les autres.",
            "quality.about", "about {0}", "environ {0}",
            "quality.pixels", "{0} pixels", "{0} pixels",

            "toggles", "Outfits and toggles", "Tenues et options",
            "toggles.count", "Outfits and toggles: {0} of {1}", "Tenues et options : {0} sur {1}",
            "toggles.none", "This avatar's menu has nothing to export.", "Le menu de cet avatar n'a rien à exporter.",
            "toggles.hint", "What you untick is left out of the avatar's menu in the game, and makes it lighter.", "Ce que vous décochez n'est pas dans le menu de l'avatar dans le jeu, et l'allège.",
            "toggles.adult", "left out", "non exporté",
            "toggles.adult.why", "Adult content is never exported: what is published on the Steam Workshop has to follow Steam's rules.", "Le contenu pour adultes n'est jamais exporté : ce qui est publié sur le Workshop doit respecter les règles de Steam.",

            "game.none", "No game that takes avatars was found on this computer.", "Aucun jeu acceptant les avatars n'a été trouvé sur cet ordinateur.",
            "game.what", "The avatar is left in the game's folder on this computer. Nothing is sent or published from here.", "L'avatar est déposé dans le dossier du jeu, sur cet ordinateur. Rien n'est envoyé ni publié d'ici.",
            "game.sandbox.what", "For Facepunch's own Sandbox, on the servers that have the VRChat Avatars addon. The avatar is made lighter: two or three outfits, simple hair and tail.", "Pour le Sandbox de Facepunch, sur les serveurs qui ont l'addon VRChat Avatars. L'avatar est allégé : deux ou trois tenues, cheveux et queue simplifiés.",
            "game.sandbox.clear", "The file is not encrypted, and the players of the server receive it when you wear the avatar. Only use an avatar you may share that way.", "Le fichier n'est pas chiffré, et les joueurs du serveur le reçoivent quand vous portez l'avatar. N'utilisez qu'un avatar que vous avez le droit de partager ainsi.",
            "game.look_again", "Look again", "Chercher à nouveau",
            "game.choose", "Choose its folder...", "Choisir son dossier...",
            "game.choose.title", "The game's folder, or its avatars/import folder", "Le dossier du jeu, ou son dossier avatars/import",
            "game.not_there", "No game takes avatars from this folder. Start the game once: it makes a folder named avatars/import. Choose that one.", "Aucun jeu ne prend d'avatars dans ce dossier. Lancez le jeu une fois : il crée un dossier avatars/import. Choisissez celui-là.",

            // -------------------------------------------------------------------------------------------- Ready or not
            "status.ready", "Ready.", "Prêt.",
            "status.warning", "Ready, with one thing to know.", "Prêt, avec une chose à savoir.",
            "status.warnings", "Ready, with {0} things to know.", "Prêt, avec {0} choses à savoir.",
            "status.blocked", "One thing to solve first.", "Une chose à régler d'abord.",
            "status.blocked_several", "{0} things to solve first.", "{0} choses à régler d'abord.",
            "export.game", "Export", "Exporter",
            "export.project", "Export into the project", "Exporter dans le projet",
            "export.server", "Export and upload", "Exporter et envoyer",

            "check.no_avatar", "No avatar", "Pas d'avatar",
            "check.no_avatar.why", "Open the scene of your avatar, or drop the avatar above.", "Ouvrez la scène de votre avatar, ou déposez l'avatar ci-dessus.",
            "check.prefab", "This avatar is not in a scene", "Cet avatar n'est pas dans une scène",
            "check.prefab.why", "It is a file of the project. Drag it into a scene, then pick it from there.", "C'est un fichier du projet. Glissez-le dans une scène, puis choisissez-le là.",
            "check.prefab.fix", "Show", "Montrer",
            "check.playing", "Unity is in play mode", "Unity est en mode lecture",
            "check.playing.why", "An avatar is exported from the scene at rest.", "Un avatar s'exporte depuis la scène à l'arrêt.",
            "check.playing.fix", "Stop", "Arrêter",
            "check.compiling", "Unity is compiling", "Unity compile",
            "check.compiling.why", "It only takes a moment.", "Cela ne prend qu'un instant.",
            "check.no_mesh", "This object has no mesh", "Cet objet n'a pas de modèle 3D",
            "check.no_mesh.why", "There is nothing to see on it, so nothing to export. Pick the avatar itself.", "Il n'y a rien à voir dessus, donc rien à exporter. Choisissez l'avatar lui-même.",
            "check.no_mesh.fix", "Show", "Montrer",
            "check.humanoid", "The avatar has no humanoid rig", "L'avatar n'a pas de squelette humanoïde",
            "check.humanoid.why", "Without one the game cannot move it. In the model's import settings, on the Rig tab, set Animation Type to Humanoid.", "Sans lui, le jeu ne peut pas l'animer. Dans les réglages d'import du modèle, onglet Rig, mettez Animation Type sur Humanoid.",
            "check.humanoid.fix", "Show the model", "Montrer le modèle",
            "check.descriptor", "No VRC Avatar Descriptor", "Pas de VRC Avatar Descriptor",
            "check.descriptor.why", "The avatar can be exported, but without its menu, its view point, lip sync and blinking. If it has a descriptor, pick the object that carries it.", "L'avatar peut être exporté, mais sans son menu, son point de vue, la synchro des lèvres ni le clignement. S'il a un descripteur, choisissez l'objet qui le porte.",
            "check.descriptor.fix", "Show", "Montrer",
            "check.no_sdk", "The VRChat SDK is not in this project", "Le SDK VRChat n'est pas dans ce projet",
            "check.no_sdk.why", "The avatar can be exported, but without its menu, its view point, lip sync, blinking and PhysBones.", "L'avatar peut être exporté, mais sans son menu, son point de vue, la synchro des lèvres, le clignement ni les PhysBones.",
            "check.no_sdk.fix", "Show", "Montrer",
            "check.view_point", "The view point is not set", "Le point de vue n'est pas réglé",
            "check.view_point.why", "The game puts your eyes there and sizes the avatar from it. Set View Position in the avatar's descriptor.", "Le jeu place vos yeux à cet endroit et en déduit la taille de l'avatar. Réglez View Position dans le descripteur de l'avatar.",
            "check.view_point.fix", "Show", "Montrer",
            "check.missing_scripts", "Objects with a missing script: {0}", "Objets dont un script manque : {0}",
            "check.missing_scripts.why", "A tool the avatar was made with is not in this project. What it adds will be missing. Install it, or remove the empty components.", "Un outil utilisé par l'avatar n'est pas dans ce projet. Ce qu'il ajoute manquera. Installez-le, ou retirez les composants vides.",
            "check.missing_scripts.fix", "Show", "Montrer",
            "check.missing_meshes", "Objects without their mesh: {0}", "Objets dont le modèle manque : {0}",
            "check.missing_meshes.why", "The file of these meshes is gone from the project. They are left out.", "Le fichier de ces modèles n'est plus dans le projet. Ils ne sont pas exportés.",
            "check.missing_meshes.fix", "Show", "Montrer",
            "check.missing_materials", "Objects without a material: {0}", "Objets sans matériau : {0}",
            "check.missing_materials.why", "The parts without a material are left out. Give them one to see them in the game.", "Les parties sans matériau ne sont pas exportées. Donnez-leur en un pour les voir dans le jeu.",
            "check.missing_materials.fix", "Show", "Montrer",
            "check.shaders", "Simplified materials: {0}", "Matériaux simplifiés : {0}",
            "check.shaders.why", "Poiyomi, lilToon and Standard are converted. Of other shaders ({1}), the colour, the opacity and the relief are kept, not the special effects.", "Poiyomi, lilToon et Standard sont convertis. Des autres shaders ({1}), la couleur, l'opacité et le relief sont gardés, pas les effets spéciaux.",
            "check.shaders.fix", "Select them", "Les sélectionner",
            "check.triangles", "A heavy avatar: {0} triangles", "Un avatar lourd : {0} triangles",
            "check.triangles.why", "Outfits that are hidden count too. It works, but costs the other players frames. Untick the outfits you do not need.", "Les tenues masquées comptent aussi. Cela marche, mais ralentit les autres joueurs. Décochez les tenues dont vous n'avez pas besoin.",
            "check.bones", "Many bones: {0}", "Beaucoup d'os : {0}",
            "check.bones.why", "Each one is moved every frame. Outfits you leave out take theirs along.", "Chacun est déplacé à chaque image. Les tenues que vous décochez emportent les leurs.",
            "check.heavy", "A large download: about {0}", "Un gros téléchargement : environ {0}",
            "check.heavy.why", "Every player who sees you downloads the avatar first.", "Chaque joueur qui vous voit télécharge d'abord l'avatar.",
            "check.heavy.fix", "Lighter textures", "Textures plus légères",
            "check.too_large", "Probably too large for {1}: about {0}", "Sans doute trop lourd pour {1} : environ {0}",
            "check.too_large.why", "The players of this game do not download avatars of more than {2} MB: they would see you in the default body.", "Les joueurs de ce jeu ne téléchargent pas les avatars de plus de {2} Mo : ils vous verraient dans le corps par défaut.",
            "check.too_large.fix", "Lighter textures", "Textures plus légères",
            "check.no_game", "The game was not found", "Le jeu n'a pas été trouvé",
            "check.no_game.why", "Start it once: it makes the folder avatars are left in. This window then finds it by itself.", "Lancez-le une fois : il crée le dossier où déposer les avatars. Cette fenêtre le trouve ensuite toute seule.",
            "check.no_game.fix", "Choose its folder", "Choisir son dossier",
            "check.no_sbox", "s&box was not found on this computer", "s&box n'a pas été trouvé sur cet ordinateur",
            "check.no_sbox.why", "Install s&box from Steam and start the game once. If it is installed somewhere else, choose the game's folder.", "Installez s&box depuis Steam et lancez le jeu une fois. S'il est installé ailleurs, choisissez le dossier du jeu.",
            "check.no_sbox.fix", "Choose its folder", "Choisir son dossier",
            "check.game_old", "{0} has to be updated", "{0} doit être mis à jour",
            "check.game_old.why", "It does not read the avatars of this exporter yet. Start the game: s&box updates it.", "Il ne lit pas encore les avatars de cet exporteur. Lancez le jeu : s&box le met à jour.",
            "check.no_project", "Choose an s&box project", "Choisissez un projet s&box",
            "check.no_project.why", "The folder that holds the project's .sbproj file, in step 3.", "Le dossier qui contient le fichier .sbproj du projet, à l'étape 3.",
            "check.no_server", "Not linked to an avatar server", "Pas relié à un serveur d'avatars",
            "check.no_server.why", "Give its address and link this Unity to your account, in step 3.", "Donnez son adresse et reliez cet Unity à votre compte, à l'étape 3.",
            "check.disk", "Not enough room on the disk: {0} free", "Pas assez de place sur le disque : {0} libres",
            "check.disk.why", "The export needs about {1}.", "L'export a besoin d'environ {1}.",
            "check.outdated", "Version {0} of the exporter is out", "La version {0} de l'exporteur est sortie",
            "check.outdated.why", "You have {1}. A game may need the newer one.", "Vous avez la {1}. Un jeu peut avoir besoin de la nouvelle.",
            "check.outdated.fix", "Update", "Mettre à jour",
            "check.outdated_by_hand", "Version {0} of the exporter is out", "La version {0} de l'exporteur est sortie",
            "check.outdated_by_hand.why", "You have {1}. A game may need the newer one.", "Vous avez la {1}. Un jeu peut avoir besoin de la nouvelle.",
            "check.outdated_by_hand.fix", "See it", "La voir",

            // -------------------------------------------------------------------------------------------- Updates
            "update.title", "Update of VRChat to s&box", "Mise à jour de VRChat to s&box",
            "update.out", "Version {0} of VRChat to s&box is out. You have {1}.\n\nUpdating replaces the exporter in this project. Your avatars are not touched.", "La version {0} de VRChat to s&box est sortie. Vous avez la {1}.\n\nLa mise à jour remplace l'exporteur dans ce projet. Vos avatars ne sont pas touchés.",
            "update.out_by_hand", "Version {0} of VRChat to s&box is out. You have {1}.\n\nThis copy does not come from the Creator Companion or a .unitypackage: update it the way you installed it.", "La version {0} de VRChat to s&box est sortie. Vous avez la {1}.\n\nCette copie ne vient ni du Creator Companion ni d'un .unitypackage : mettez-la à jour comme vous l'avez installée.",
            "update.now", "Update now", "Mettre à jour",
            "update.later", "Later", "Plus tard",
            "update.news", "What's new", "Nouveautés",
            "update.page", "Open the page", "Ouvrir la page",
            "update.none", "You have the newest version ({0}).", "Vous avez la dernière version ({0}).",
            "update.no_answer", "The list of versions could not be read. Try again later.", "La liste des versions n'a pas pu être lue. Réessayez plus tard.",
            "update.downloading", "Downloading the new version", "Téléchargement de la nouvelle version",
            "update.done", "VRChat to s&box is now version {0}", "VRChat to s&box est maintenant en version {0}",
            "update.busy", "Unity is playing or compiling. Update again once it is done.", "Unity est en lecture ou compile. Relancez la mise à jour ensuite.",
            "update.damaged", "What was downloaded is not the version that was published.", "Ce qui a été téléchargé n'est pas la version publiée.",
            "update.failed", "The update was not installed. {0}", "La mise à jour n'a pas été installée. {0}",
            "update.not_back", "It stopped in the middle ({0}) and the old version could not be put back. Its files are in {1}: install the exporter again from its page.", "Elle s'est arrêtée au milieu ({0}) et l'ancienne version n'a pas pu être remise. Ses fichiers sont dans {1} : réinstallez l'exporteur depuis sa page.",

            // -------------------------------------------------------------------------------------------- Advanced
            "advanced", "Advanced", "Avancé",
            "advanced.place", "Export to", "Exporter vers",
            "advanced.options", "Options of this avatar", "Options de cet avatar",
            "advanced.reset", "Back to the usual options", "Revenir aux options habituelles",
            "place.game", "A game", "Un jeu",
            "place.project", "s&box project", "Projet s&box",
            "place.server", "Avatar server", "Serveur d'avatars",
            "place.game.what", "For players: the avatar waits in the game's menu.", "Pour les joueurs : l'avatar attend dans le menu du jeu.",
            "place.project.what", "For developers: the model, materials and code of the avatar, as files of an s&box project.", "Pour les développeurs : le modèle, les matériaux et le code de l'avatar, en fichiers d'un projet s&box.",
            "place.server.what", "For groups that host one: the avatar is sent to your account on that server.", "Pour les groupes qui en hébergent un : l'avatar est envoyé à votre compte sur ce serveur.",
            "place.to_game", "Export to a game instead", "Exporter plutôt vers un jeu",

            "option.name", "File name", "Nom du fichier",
            "option.name.hint", "Lower case letters, digits and underscores. Keep it to update an avatar you exported before.", "Lettres minuscules, chiffres et tirets bas. Gardez-le pour mettre à jour un avatar déjà exporté.",
            "option.texture", "Largest texture", "Texture maximale",
            "option.texture.hint", "In pixels. Larger textures are scaled down.", "En pixels. Les textures plus grandes sont réduites.",
            "option.toggles", "Export the menu, gestures and faces", "Exporter le menu, les gestes et les expressions",
            "option.toggles.hint", "Off, the avatar stays in the outfit it loads with, and is lighter.", "Décoché, l'avatar reste dans la tenue qu'il porte au chargement, et il est plus léger.",
            "option.build", "Build the avatar like an upload", "Construire l'avatar comme pour une mise en ligne",
            "option.build.hint", "Runs VRCFury and the other VRChat build tools on the copy, so that what they add is exported.", "Lance VRCFury et les autres outils VRChat sur la copie, pour que ce qu'ils ajoutent soit exporté.",
            "option.optimizers", "Let avatar optimizers run", "Laisser agir les optimiseurs d'avatar",
            "option.optimizers.hint", "They merge meshes and rewrite shaders. Leave it off so that the materials can be converted.", "Ils fusionnent les modèles et réécrivent les shaders. Laissez décoché pour que les matériaux soient convertis.",
            "option.defaults", "Start in the default outfit", "Commencer dans la tenue par défaut",
            "option.defaults.hint", "Plays the avatar's toggles to where they are when it loads in VRChat. Off, it starts as the scene shows it.", "Met les options de l'avatar comme à son chargement dans VRChat. Décoché, il commence tel que la scène le montre.",
            "option.shapes", "Export blend shapes", "Exporter les blend shapes",
            "option.shapes.hint", "Lip sync, blinking, faces and every other shape that changes.", "Synchro des lèvres, clignement, expressions et toute autre forme qui change.",
            "option.picture", "Take a picture of the avatar", "Prendre une photo de l'avatar",
            "option.picture.hint", "For the game's menus.", "Pour les menus du jeu.",
            "option.update", "Update the toon shader and the avatar code in the project", "Mettre à jour le shader et le code des avatars dans le projet",
            "option.update.hint", "Off, they are only copied when the project does not have them.", "Décoché, ils ne sont copiés que si le projet ne les a pas.",

            "project.folder", "Project folder", "Dossier du projet",
            "project.folder.hint", "The folder of the s&box project: the one with its .sbproj file", "Le dossier du projet s&box : celui qui contient son fichier .sbproj",
            "project.into", "Into Assets/avatars/{0}/", "Dans Assets/avatars/{0}/",
            "project.missing", "This folder has no .sbproj file.", "Ce dossier n'a pas de fichier .sbproj.",

            "server.address", "Address", "Adresse",
            "server.address.hint", "The avatar server the game uses: https://...", "Le serveur d'avatars que le jeu utilise : https://...",
            "server.what", "Give the address of the avatar server your game uses.", "Donnez l'adresse du serveur d'avatars que votre jeu utilise.",
            "server.linked_as", "Linked as Steam player {0}", "Relié au joueur Steam {0}",
            "server.linked", "Linked", "Relié",
            "server.unlink", "Unlink", "Délier",
            "server.not_linked", "This Unity is not linked to your account on that server yet. The link lets it upload avatars as you, and nothing else.", "Cet Unity n'est pas encore relié à votre compte sur ce serveur. Le lien lui permet d'envoyer des avatars en votre nom, et rien d'autre.",
            "server.link", "Link this Unity to my account", "Relier cet Unity à mon compte",
            "server.code", "In the game, open the console and give this code to the command that links the exporter. This window notices by itself.", "Dans le jeu, ouvrez la console et donnez ce code à la commande qui relie l'exporteur. Cette fenêtre le remarque toute seule.",
            "server.copy_code", "Copy the code", "Copier le code",
            "server.as", "Upload as", "Envoyer comme",
            "server.new", "A new avatar", "Un nouvel avatar",
            "server.replace", "Update of {0} (version {1}, {2})", "Mise à jour de {0} (version {1}, {2})",
            "server.replace.disabled", "Update of {0} (version {1}, {2}), taken down", "Mise à jour de {0} (version {1}, {2}), retiré",
            "server.name", "Name players see", "Nom vu par les joueurs",
            "server.name.hint", "The avatar's name on the server.", "Le nom de l'avatar sur le serveur.",
            "server.who", "Who may wear it", "Qui peut le porter",
            "server.private", "Only you", "Vous seul",
            "server.public", "Anyone who has its number", "Toute personne qui a son numéro",
            "server.rights", "Only upload what you may share: an avatar or an asset you bought usually comes with a licence that says where it can go.", "N'envoyez que ce que vous pouvez partager : un avatar ou un asset acheté a en général une licence qui dit où il peut aller.",

            // -------------------------------------------------------------------------------------------- During
            "progress.title", "Exporting to s&box", "Export vers s&box",
            "progress.step", "Step {0} of {1}. {2}", "Étape {0} sur {1}. {2}",
            "progress.Build", "Building the avatar like an upload", "Construction de l'avatar comme pour une mise en ligne",
            "progress.Read", "Reading the toggles, the face and the PhysBones", "Lecture des options, du visage et des PhysBones",
            "progress.Model", "Reading the meshes", "Lecture des modèles",
            "progress.Materials", "Converting the materials", "Conversion des matériaux",
            "progress.Write", "Writing the avatar", "Écriture de l'avatar",
            "progress.Picture", "Taking its picture", "Prise de la photo",
            "progress.HandOver", "Handing it over", "Remise de l'avatar",

            // -------------------------------------------------------------------------------------------- After
            "result.done", "{0} is exported", "{0} est exporté",
            "result.size", "Size", "Taille",
            "result.triangles", "Triangles", "Triangles",
            "result.meshes", "Meshes", "Modèles",
            "result.materials", "Materials", "Matériaux",
            "result.bones", "Bones", "Os",
            "result.shapes", "Blend shapes", "Blend shapes",
            "result.physbones", "PhysBones", "PhysBones",
            "result.back", "Back", "Retour",
            "result.exact", "Every material was converted in full.", "Tous les matériaux ont été convertis entièrement.",
            "result.remarks", "Remarks", "Remarques",
            "result.approximated", "Not quite as in VRChat: {0} materials", "Pas tout à fait comme dans VRChat : {0} matériaux",
            "result.approximated.one", "Not quite as in VRChat: 1 material", "Pas tout à fait comme dans VRChat : 1 matériau",
            "result.approximated.why", "These effects have no counterpart in the game yet. The rest of each material is there.", "Ces effets n'ont pas encore d'équivalent dans le jeu. Le reste de chaque matériau est là.",
            "result.details", "Full report", "Rapport complet",
            "result.copy", "Copy", "Copier",
            "result.failed", "The avatar was not exported", "L'avatar n'a pas été exporté",
            "result.failed.safe", "Your avatar and your project are as they were. If you ask for help, join the full report.", "Votre avatar et votre projet sont comme avant. Si vous demandez de l'aide, joignez le rapport complet.",

            "next", "Next", "Ensuite",
            "next.game", "Open {0}: its avatar menu opens on your avatar.", "Ouvrez {0} : son menu des avatars s'ouvre sur le vôtre.",
            "next.game.open", "s&box is open. If {0} is running, go to it: its avatar menu has opened on your avatar. If not, start it from s&box.", "s&box est ouvert. Si {0} est lancé, allez-y : son menu des avatars s'est ouvert sur le vôtre. Sinon, lancez-le depuis s&box.",
            "next.game.publish", "There you can try it, and publish it with one button. Nothing is public until you press it.", "Vous pourrez l'y essayer, et le publier avec un bouton. Rien n'est public tant que vous n'appuyez pas dessus.",
            "next.sandbox", "In the Sandbox, on a server with the VRChat Avatars addon, hold the inspect key and open \"VRChat Avatar\": your avatar is in the list.", "Dans le Sandbox, sur un serveur avec l'addon VRChat Avatars, maintenez la touche d'inspection et ouvrez « VRChat Avatar » : votre avatar est dans la liste.",
            "next.sandbox.server", "To host one yourself, create a game and turn the addon on in its list of addons.", "Pour en héberger un vous-même, créez une partie et activez l'addon dans sa liste d'addons.",
            "next.start", "Open {0}", "Ouvrir {0}",
            "next.folder", "Show in folder", "Montrer dans le dossier",
            "next.server", "In the game, wear it with its number:", "Dans le jeu, portez-le avec son numéro :",
            "next.copy_number", "Copy the number", "Copier le numéro",
            "next.project", "Open the s&box project: the editor compiles the model and its materials.", "Ouvrez le projet s&box : l'éditeur compile le modèle et ses matériaux.",

            "problem.cancelled", "The export was cancelled. Nothing was changed.", "L'export a été annulé. Rien n'a été modifié.",
            "problem.no_avatar", "There is no avatar to export.", "Il n'y a pas d'avatar à exporter.",
            "problem.no_project", "The s&box project's Assets folder was not found.", "Le dossier Assets du projet s&box n'a pas été trouvé.",
            "problem.no_game_folder", "The game's folder is gone ({0}). Start the game once: it makes it again.", "Le dossier du jeu n'existe plus ({0}). Lancez le jeu une fois : il le recrée.",
            "problem.sandbox", "The avatar could not be prepared for the Sandbox: {0}", "L'avatar n'a pas pu être préparé pour le Sandbox : {0}",
            "problem.sandbox_large", "The avatar is too large for the Sandbox: {0} MB, and players send each other {1} MB at most. Hide what it does not need, or export a lighter one.", "L'avatar est trop gros pour le Sandbox : {0} Mo, et les joueurs s'envoient {1} Mo au plus. Masquez ce dont il n'a pas besoin, ou exportez-en un plus léger.",
            "problem.not_linked", "This Unity is not linked to the avatar server yet.", "Cet Unity n'est pas encore relié au serveur d'avatars.",
            "problem.build_tools", "The VRChat build tools removed the avatar while building it. Try to upload it to VRChat: the SDK says what is wrong.", "Les outils VRChat ont supprimé l'avatar en le construisant. Essayez de le mettre en ligne dans VRChat : le SDK dit ce qui ne va pas.",
            "problem.empty", "There is nothing to see on this avatar: none of its meshes that are shown has a material.", "Il n'y a rien à voir sur cet avatar : aucun de ses modèles affichés n'a de matériau.",
            "problem.disk_full", "The disk is full. Make some room and export again.", "Le disque est plein. Faites de la place et exportez à nouveau.",
            "problem.memory", "Unity ran out of memory. Restart Unity, choose lighter textures and export again.", "Unity n'a plus assez de mémoire. Redémarrez Unity, choisissez des textures plus légères et exportez à nouveau.",
            "problem.file", "A file could not be written: {0} Close the program that uses it, then export again.", "Un fichier n'a pas pu être écrit : {0} Fermez le programme qui l'utilise, puis exportez à nouveau.",
            "problem.unexpected", "Something unexpected happened ({0}: {1}). The full report and Unity's console say more.", "Quelque chose d'inattendu s'est produit ({0} : {1}). Le rapport complet et la console d'Unity en disent plus.",

            // -------------------------------------------------------------------------------------------- What materials lose
            "lost.out", "Left out: {0}.", "Non repris : {0}.",
            "lost.close", "Close, but not the same: {0}.", "Proche, mais pas identique : {0}.",
            "lost.shader", "its shader ({0}), read as Unity's Standard one", "son shader ({0}), lu comme le Standard d'Unity",
        } );

        private static Dictionary<string, string[]> Read( string[] rows )
        {
            var table = new Dictionary<string, string[]>( StringComparer.Ordinal );
            for ( var i = 0; i + 2 < rows.Length; i += 3 ) table.Add( rows[i], new[] { rows[i + 1], Spaces( rows[i + 2] ) } );
            return table;
        }

        // French puts a space before these signs, at which a line must not break
        private static string Spaces( string french )
        {
            return french.Replace( " :", " :" ).Replace( " ?", " ?" ).Replace( " !", " !" ).Replace( " ;", " ;" );
        }
    }
}
