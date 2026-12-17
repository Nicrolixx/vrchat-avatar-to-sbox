using System;
using System.Collections.Generic;

namespace VRChatToSbox
{
    /// <summary>
    /// The French of what <see cref="MaterialConversion"/> says a material lost. It reports in English, in these words; the
    /// window shows a phrase that is not here as it was reported.
    /// </summary>
    internal static class MaterialTexts
    {
        private static readonly Dictionary<string, string> French = new Dictionary<string, string>( StringComparer.Ordinal )
        {
            ["a clear coat without its tints"] = "un vernis sans ses teintes",
            ["a colour image that isn't turned"] = "une image de couleur qui n'est pas tournée",
            ["a colour layer that light doesn't change, lit with the rest"] = "une couche de couleur insensible à la lumière, éclairée comme le reste",
            ["a cube map without its brightness, contrast and saturation"] = "un reflet (cube map) sans ses réglages de luminosité, contraste et saturation",
            ["a decal drawn by its outline (MSDF), as a plain image"] = "un motif dessiné par son contour (MSDF), repris en simple image",
            ["a decal without its colour adjustment"] = "un motif (decal) sans son réglage de couleur",
            ["a decal without its colour fringes"] = "un motif (decal) sans ses franges de couleur",
            ["a decal without its depth"] = "un motif (decal) sans sa profondeur",
            ["a dissolve from the middle, as one by its noise"] = "une dissolution depuis le centre, faite selon son bruit",
            ["a dissolve that comes and goes by itself, held still"] = "une dissolution qui va et vient seule, figée",
            ["a map read from its strongest channel only"] = "une texture lue sur son canal principal seulement",
            ["a mask on other texture coordinates than the first"] = "un masque sur d'autres UV que les premiers",
            ["a mask that moves, held still"] = "un masque animé, figé",
            ["a matcap blurred evenly"] = "un matcap flouté de façon uniforme",
            ["a matcap that doesn't change the opacity"] = "un matcap qui ne change pas l'opacité",
            ["a matcap without its own normal map"] = "un matcap sans sa propre normal map",
            ["a matcap without its round mask"] = "un matcap sans son masque rond",
            ["a metallic surface without its metallic mask"] = "une surface métallique sans son masque",
            ["a normal map tiled unlike the colour, laid as the colour is"] = "une normal map répétée autrement que la couleur, posée comme elle",
            ["a rim that doesn't turn away from the light"] = "une lumière de bord (rim) qui ne suit pas l'éclairage",
            ["a scrolling emission without its own curve"] = "une émission défilante sans sa propre courbe",
            ["a shadow border mask read without its shift"] = "un masque de bord d'ombre lu sans son décalage",
            ["a shared mask that is painted at run time"] = "un masque partagé, peint pendant le jeu",
            ["a theme colour without its own hue, saturation and value shift"] = "une couleur de thème sans son propre réglage de teinte, saturation et valeur",
            ["an animated alpha mask, held still"] = "un masque d'opacité animé, figé",
            ["an animated decal, held on its sheet"] = "un motif (decal) animé, figé sur sa planche",
            ["an animated shading type, held still"] = "un type d'ombrage animé, figé",
            ["an emission that is added rather than screened or multiplied"] = "une émission ajoutée plutôt que fondue ou multipliée",
            ["an outline pushed to one side, as one all around"] = "un contour décalé d'un côté, fait tout autour",
            ["an outline without its colour in the light"] = "un contour sans sa couleur en pleine lumière",
            ["an outline without its direction map"] = "un contour sans sa texture de direction",
            ["an outline without its saturation, value and gamma"] = "un contour sans ses réglages de saturation, valeur et gamma",
            ["distorted or local texture coordinates, read as the first"] = "des UV déformés ou locaux, lus comme les premiers",
            ["emission without its depth"] = "une émission sans sa profondeur",
            ["emission without its fluorescence"] = "une émission sans sa fluorescence",
            ["emission without its saturation"] = "une émission sans sa saturation",
            ["glitter that doesn't follow the light"] = "des paillettes qui ne suivent pas la lumière",
            ["glitter whose flakes all point the same way"] = "des paillettes toutes orientées pareil",
            ["glitter without its sprite sheet"] = "des paillettes sans leur planche d'images",
            ["lilToon Lite, read as the full shader"] = "lilToon Lite, lu comme le shader complet",
            ["one highlight instead of two"] = "un seul reflet au lieu de deux",
            ["parts hidden by the third or fourth texture coordinates, read as the first"] = "des parties cachées par les troisièmes ou quatrièmes UV, lus comme les premiers",
            ["pixel art sampling"] = "l'affichage net du pixel art",
            ["reflections of the map instead of the material's own cube map"] = "les reflets de la carte au lieu de ceux du matériau",
            ["several ramps in one image, the middle one for all"] = "plusieurs dégradés d'ombre dans une image, celui du milieu pour tous",
            ["shade maps that multiply the colour, as ones that replace it"] = "des textures d'ombre qui multiplient la couleur, reprises en la remplaçant",
            ["soft additive blending, as an additive one"] = "un mélange additif doux, repris en additif",
            ["stochastic sampling"] = "l'échantillonnage stochastique",
            ["texture coordinates made up from the view or the place"] = "des UV calculés selon la vue ou le lieu",
            ["the back face's colour without its hue shift"] = "la couleur des faces arrière sans son décalage de teinte",
            ["the darkening rim, laid with the other rim"] = "le bord assombri, posé avec l'autre bord (rim)",
            ["the edge of the dissolve"] = "le bord de la dissolution",
            ["the third and fourth texture coordinates, read as the first"] = "les troisièmes et quatrièmes UV, lus comme les premiers",
            ["the toon highlight's strength and size"] = "la force et la taille du reflet toon",
            ["where a decal changes the opacity"] = "là où un motif (decal) change l'opacité",
            ["wrapped shading without its colour"] = "un ombrage enveloppant sans sa couleur",
            ["skin shading, as a soft one"] = "un ombrage de peau, repris en ombrage doux",
            ["cloth shading, as a soft one"] = "un ombrage de tissu, repris en ombrage doux",
            ["shading by a distance field, as a soft one"] = "un ombrage par champ de distance, repris en ombrage doux",
            ["AudioLink reactions"] = "les réactions à la musique (AudioLink)",
            ["a colour layer's dissolve"] = "la dissolution d'une couche de couleur",
            ["a colour layer's fade by distance"] = "le fondu d'une couche de couleur selon la distance",
            ["a decal's video"] = "la vidéo d'un motif (decal)",
            ["a dissolve by place"] = "une dissolution selon le lieu",
            ["a flipbook without images"] = "une animation d'images (flipbook) sans images",
            ["a light from a forced direction"] = "une lumière de direction imposée",
            ["a light of a forced colour"] = "une lumière de couleur imposée",
            ["a map that blurs the shadow's border"] = "une texture qui floute le bord de l'ombre",
            ["a map that moves the shadow's border beside the occlusion map"] = "une texture qui déplace le bord de l'ombre en plus de l'occlusion",
            ["an emission's colours in turn"] = "les couleurs successives d'une émission",
            ["an outline without its surface"] = "un contour sans sa surface",
            ["anisotropic highlights"] = "les reflets anisotropes (cheveux, métal brossé)",
            ["dissolving by texture coordinate tile"] = "la dissolution par tuile d'UV",
            ["faces hidden by their texture coordinate tile"] = "les faces cachées par leur tuile d'UV",
            ["fading up close"] = "l'effacement de près",
            ["fur"] = "la fourrure",
            ["height map"] = "le relief par texture de hauteur",
            ["its stencil"] = "le stencil",
            ["outline directions kept in the vertex colours"] = "les directions de contour gardées dans les couleurs des sommets",
            ["parallax"] = "le faux relief (parallaxe)",
            ["parts hidden by the numbers of their vertices"] = "les parties cachées par le numéro de leurs sommets",
            ["refraction"] = "la réfraction",
            ["the colour mask's own normal, metallic and smoothness maps"] = "les textures de relief, métal et lissage propres au masque de couleurs",
            ["the face's flat shadow mask"] = "le masque d'ombre plate du visage",
            ["the fake shadow's place by the light"] = "la fausse ombre placée selon la lumière",
            ["the gem's refraction"] = "la réfraction de la gemme",
            ["the gradation map"] = "la texture de dégradé",
            ["the rim on the side away from the light"] = "la lumière de bord (rim) du côté de l'ombre",
            ["the second normal map beside the detail one"] = "la seconde normal map en plus de celle de détail",
            ["the tint that replaces the hue"] = "la teinte qui remplace la couleur",
            ["vertices moved by the material"] = "la forme animée par le matériau",
            ["pathing"] = "les lignes animées (pathing)",
            ["mirror options"] = "l'aspect différent dans les miroirs",
            ["touch glow"] = "la lueur au toucher",
            ["depth rim lighting"] = "la lueur près des objets (depth rim)",
            ["depth bulge"] = "le gonflement selon la profondeur",
            ["truchet pattern"] = "le motif truchet",
            ["voronoi pattern"] = "le motif voronoï",
            ["AudioLink decal"] = "le motif AudioLink",
            ["AudioLink volume colour"] = "la couleur selon le volume (AudioLink)",
            ["texture coordinate distortion"] = "la déformation des UV",
            ["internal parallax"] = "la parallaxe interne",
            ["video effects"] = "les effets vidéo",
            ["text"] = "le texte",
            ["black light mask"] = "le masque de lumière noire",
            ["colour grading after the light"] = "l'étalonnage des couleurs après la lumière",
            ["opacity by the angle of view"] = "l'opacité selon l'angle de vue",
            ["opacity by the angle of the head"] = "l'opacité selon l'angle de la tête",
            ["opacity by distance"] = "l'opacité selon la distance",
            ["the second flipbook"] = "la seconde animation d'images (flipbook)",
        };

        public static string Get( string phrase )
        {
            return Texts.Language == Texts.French && French.TryGetValue( phrase, out var french ) ? french : phrase;
        }

        /// <summary>
        /// The phrases of a list that was joined with commas. Some have a comma themselves: the longest known one is taken.
        /// </summary>
        public static List<string> Split( string joined )
        {
            var pieces = joined.Split( new[] { ", " }, StringSplitOptions.RemoveEmptyEntries );
            var phrases = new List<string>();
            for ( var i = 0; i < pieces.Length; i++ )
            {
                var taken = 1;
                var phrase = pieces[i];
                for ( var count = Math.Min( 4, pieces.Length - i ); count > 1; count-- )
                {
                    var longer = string.Join( ", ", pieces, i, count );
                    if ( !French.ContainsKey( longer ) ) continue;
                    phrase = longer;
                    taken = count;
                    break;
                }

                phrases.Add( phrase );
                i += taken - 1;
            }

            return phrases;
        }
    }
}
