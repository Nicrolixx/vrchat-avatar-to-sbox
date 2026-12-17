using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor.Animations;
using UnityEngine;

namespace VRChatToSbox
{
    /// <summary>
    /// The avatar's toggles, gestures and expressions: what its FX controller can change, its parameters and its menu.
    /// </summary>
    internal sealed class AnimatorExporter
    {
        private const int IconSize = 128;

        private FxReading reading;
        private FxReach reach;
        private MenuPage menu;
        private ExportSettings settings;
        private AvatarData data;
        private readonly List<KeyValuePair<Transform, Vector3>> scaled = new List<KeyValuePair<Transform, Vector3>>();

        /// <summary>
        /// The entries of an avatar's menu, for a person to choose from. The avatar is the one of the scene: what its build
        /// tools will add is read from their components where that is known.
        /// </summary>
        internal static List<MenuControl> ListControls( GameObject avatar )
        {
            try
            {
                return avatar != null ? MenuReader.ToControls( MenuReader.ReadUnbuilt( avatar ) ) : new List<MenuControl>();
            }
            catch ( Exception e )
            {
                Debug.LogWarning( $"[Avatar export] The avatar's menu could not be read ({e.GetType().Name}: {e.Message})." );
                return new List<MenuControl>();
            }
        }

        /// <summary>Reads the controller and the menu, and notes in <paramref name="use"/> all they may change.</summary>
        public static AnimatorExporter Collect( GameObject avatar, AvatarData data, AvatarUse use, ExportSettings settings, ExportReport report )
        {
            // What is adult is not exported, shown or not
            var root = avatar.transform;
            var hidden = 0;
            foreach ( var renderer in avatar.GetComponentsInChildren<Renderer>( true ) )
            {
                if ( !renderer.enabled || !ContentFilter.IsAdult( renderer.transform, root ) ) continue;
                renderer.enabled = false;
                if ( renderer.gameObject.activeInHierarchy ) hidden++;
            }

            if ( hidden > 0 ) report.Info( $"{hidden} meshes of adult systems are left out." );

            var exporter = new AnimatorExporter { settings = settings, data = data };
            try
            {
                exporter.reading = FxReading.Of( avatar );
                if ( exporter.reading == null )
                {
                    report.Info( "The avatar has no FX controller: it has no toggles." );
                    return exporter;
                }

                exporter.Read( avatar, use, report );
            }
            catch ( Exception e )
            {
                exporter.reading = null;
                report.Warn( $"The avatar's expressions could not be read, it is exported without them ({e.GetType().Name}: {e.Message})." );
                Debug.LogException( e );
            }

            return exporter;
        }

        private void Read( GameObject avatar, AvatarUse use, ExportReport report )
        {
            var graph = reading.Graph;
            var targets = reading.Targets;
            var root = avatar.transform;

            var adultLayers = graph.Layers.RemoveAll( l => ContentFilter.IsAdult( l.Name ) );
            menu = MenuReader.ReadBuilt( avatar );
            reach = new FxReach( graph );
            SetSources( avatar, report );
            reach.Run();

            foreach ( var layer in graph.Layers ) ReadMask( layer );
            FindValues();

            // What can be seen or can work, now or once something switches it
            var objects = targets.All.Where( t => t.Kind == FxTargetKind.Object && t.Kept ).ToDictionary( t => t.Transform );
            var enabled = targets.All.Where( t => t.Kept && ( t.Kind == FxTargetKind.Renderer || t.Kind == FxTargetKind.PhysBone || t.Kind == FxTargetKind.Contact || t.Kind == FxTargetKind.Constraint ) )
                .GroupBy( t => t.Component ).ToDictionary( g => g.Key, g => g.ToList() );

            bool CanBeActive( Transform transform )
            {
                for ( var t = transform; t != null && t != root; t = t.parent )
                {
                    if ( !t.gameObject.activeSelf && !( objects.TryGetValue( t, out var target ) && CanBeOn( target ) ) ) return false;
                    if ( t.CompareTag( "EditorOnly" ) ) return false;
                }

                return true;
            }

            var seen = new HashSet<Renderer>();
            var needed = new HashSet<Transform>();
            var moved = new HashSet<Transform>();
            void Need( HashSet<Transform> set, Transform transform )
            {
                for ( var t = transform; t != null && t != root && set.Add( t ); t = t.parent ) { }
            }

            foreach ( var component in avatar.GetComponentsInChildren<Component>( true ) )
            {
                if ( component == null || component is Transform || ContentFilter.IsAdult( component.transform, root ) || !CanBeActive( component.transform ) ) continue;

                if ( component is SkinnedMeshRenderer || component is MeshRenderer )
                {
                    var renderer = (Renderer)component;
                    if ( !renderer.enabled && !( enabled.TryGetValue( renderer, out var switches ) && switches.Any( CanBeOn ) ) ) continue;
                    seen.Add( renderer );
                    Need( needed, renderer.transform );
                    if ( renderer is SkinnedMeshRenderer skinned && skinned.bones.Length > 0 ) foreach ( var bone in skinned.bones ) Need( moved, bone );
                    else Need( moved, renderer.transform );
                    if ( !renderer.enabled || !renderer.gameObject.activeInHierarchy ) use.Renderers.Add( renderer );
                }
                else if ( IsWorking( component ) )
                {
                    Need( needed, component.transform );
                    Need( moved, component.transform );
                    if ( AvatarData.IsConstraint( component ) ) foreach ( var bone in AvatarData.BonesOf( component ) ) Need( moved, bone );
                    else Need( moved, Reflect.Get<Transform>( component, "rootTransform" ) );

                    if ( enabled.TryGetValue( component, out var switches ) && switches.Any( CanBeOn ) ) use.Components.Add( component );
                }
            }

            foreach ( var target in targets.All )
            {
                if ( !target.Kept ) continue;
                switch ( target.Kind )
                {
                    case FxTargetKind.Object:
                        target.Kept = needed.Contains( target.Transform );
                        if ( target.Kept ) use.Objects.Add( target.Transform );
                        break;

                    case FxTargetKind.Renderer:
                        target.Kept = seen.Contains( target.Renderer );
                        break;

                    case FxTargetKind.Morph:
                        target.Kept = seen.Contains( target.Renderer );
                        if ( target.Kept ) use.AddShape( target.Renderer, target.Name );
                        break;

                    case FxTargetKind.Slot:
                        target.Kept = seen.Contains( target.Renderer );
                        if ( target.Kept ) use.AnimatedMaterials.Add( target.Renderer );
                        break;

                    case FxTargetKind.Position:
                    case FxTargetKind.Rotation:
                    case FxTargetKind.Scale:
                        target.Kept = moved.Contains( target.Transform );
                        if ( !target.Kept ) break;
                        use.Bones.Add( target.Transform );
                        if ( target.Kind == FxTargetKind.Scale ) Unhide( target );
                        break;
                }
            }

            ReadMaterials( seen, use );

            var left = targets.All.Count( t => t.Kept && t.Kind != FxTargetKind.Parameter );
            report.Info( $"Expressions: {graph.Layers.Count} FX layers, {left} things they change on the avatar ({use.Objects.Count} objects, {use.Renderers.Count} hidden meshes that can be shown, " +
                $"{targets.All.Count( t => t.Kept && t.Kind == FxTargetKind.Morph )} blend shapes, {use.Bones.Count} moving transforms, {targets.All.Count( t => t.Kept && t.Kind == FxTargetKind.Material )} material values, {use.ExtraMaterials.Count} materials to swap in)." );
            if ( reading.Compressed > 0 ) report.Info( $"{reading.Compressed} parameters that VRCFury sends in turns are sent as they are." );
            if ( targets.Muscles > 0 ) report.Info( $"{targets.Muscles} curves of the FX layers pose the body: they are left out, the game animates it." );
            if ( adultLayers > 0 || targets.Adult > 0 ) report.Info( $"{adultLayers} layers and {targets.Adult} curves of adult systems are left out." );
            if ( targets.Unsupported.Count > 0 ) report.Info( "Animated and not converted: " + string.Join( ", ", targets.Unsupported.Take( 12 ).Select( p => p.Key + " (" + p.Value + ")" ) ) + "." );
        }

        private static bool CanBeOn( FxTarget target ) => target.Varies || target.Values.Any( v => v[0] != 0f );

        private static bool IsWorking( Component component )
        {
            if ( component is UnityEngine.Animations.IConstraint ) return true;
            for ( var type = component.GetType(); type != null; type = type.BaseType )
            {
                if ( type.Name == "VRCPhysBoneBase" || type.Name == "ContactBase" || type.Name == "VRCConstraintBase" ) return true;
            }

            return false;
        }

        /// <summary>Notes what gives each parameter its values, beside the controller itself.</summary>
        private void SetSources( GameObject avatar, ExportReport report )
        {
            var parameters = reading.Graph.Parameters;
            foreach ( var pair in FxReading.Fed )
            {
                if ( !parameters.TryGetValue( pair.Key, out var parameter ) ) continue;
                if ( pair.Value == null ) parameter.AddAny();
                else foreach ( var value in pair.Value ) parameter.Add( value );
            }

            var unmatched = new HashSet<string>( settings.ExcludedControls );
            var excluded = 0;
            var adult = 0;
            void Visit( MenuPage page )
            {
                foreach ( var entry in page.Entries )
                {
                    if ( !entry.IsNextPage )
                    {
                        unmatched.Remove( entry.Path );
                        if ( entry.IsAdult ) { adult++; continue; }
                        if ( settings.IsExcluded( entry.Path ) )
                        {
                            excluded++;
                            if ( entry.Page != null && !entry.GoesBack ) Forget( entry.Page );
                            continue;
                        }

                        if ( parameters.TryGetValue( entry.Parameter, out var set ) )
                        {
                            set.Add( 0f );
                            set.Add( entry.Value );
                        }

                        foreach ( var axis in entry.Axes ) if ( parameters.TryGetValue( axis, out var moved ) ) moved.AddAny();
                    }

                    if ( entry.Page != null && !entry.GoesBack ) Visit( entry.Page );
                }
            }

            void Forget( MenuPage page )
            {
                foreach ( var entry in page.Entries )
                {
                    unmatched.Remove( entry.Path );
                    if ( entry.Page != null && !entry.GoesBack ) Forget( entry.Page );
                }
            }

            Visit( menu );
            if ( excluded > 0 ) report.Info( $"{excluded} menu entries are left out as asked, with what only they show." );
            if ( adult > 0 ) report.Info( $"{adult} menu entries of adult content are left out." );
            foreach ( var path in unmatched ) report.Warn( $"The menu entry '{path}' to leave out is not in the built avatar's menu: check what it shows is not exported." );

            foreach ( var component in avatar.GetComponentsInChildren<Component>( true ) )
            {
                if ( component == null ) continue;
                var type = component.GetType().Name;
                if ( type != "VRCPhysBone" && type != "VRCContactReceiver" || ContentFilter.IsAdult( component.transform, avatar.transform ) ) continue;
                var name = Reflect.Get<string>( component, "parameter" );
                if ( string.IsNullOrEmpty( name ) || ContentFilter.IsAdult( name ) ) continue;
                if ( type == "VRCContactReceiver" )
                {
                    if ( !Reflect.List<string>( component, "collisionTags" ).Any( ContentFilter.IsAdult ) && parameters.TryGetValue( name, out var contact ) ) contact.AddAny();
                    continue;
                }

                foreach ( var suffix in new[] { "_IsGrabbed", "_IsPosed", "_Angle", "_Stretch", "_Squish" } )
                {
                    if ( parameters.TryGetValue( name + suffix, out var bone ) ) bone.AddAny();
                }
            }
        }

        private void ReadMask( FxLayer layer )
        {
            if ( layer.Mask == null || layer.Mask.transformCount == 0 ) return;
            var active = new Dictionary<string, bool>( StringComparer.Ordinal );
            for ( var i = 0; i < layer.Mask.transformCount; i++ ) active[layer.Mask.GetTransformPath( i )] = layer.Mask.GetTransformActive( i );

            foreach ( var target in reading.Targets.All )
            {
                if ( target.Kind != FxTargetKind.Position && target.Kind != FxTargetKind.Rotation && target.Kind != FxTargetKind.Scale ) continue;
                if ( active.TryGetValue( target.Transform.PathFrom( reading.Targets.Root ), out var on ) && !on ) layer.Masked.Add( target );
            }
        }

        /// <summary>
        /// What each target can come to be, the layers above hiding the ones below: a value that is always the same is
        /// already on the avatar, and what it belongs to does not change.
        /// </summary>
        private void FindValues()
        {
            foreach ( var target in reading.Targets.All ) target.AddValue( target.Default );

            foreach ( var layer in reading.Graph.Layers )
            {
                if ( !layer.HasOutput ) continue;
                var states = layer.States.Where( s => s.Reached ).ToList();
                var values = new Dictionary<FxTarget, List<FxCurve>>();
                var partial = new HashSet<FxTarget>();
                var counts = new Dictionary<FxTarget, int>();
                foreach ( var state in states )
                {
                    var own = new Dictionary<FxTarget, List<FxCurve>>();
                    FxReach.Curves( state.Motion, true, own, partial );
                    foreach ( var pair in own )
                    {
                        counts[pair.Key] = counts.TryGetValue( pair.Key, out var count ) ? count + 1 : 1;
                        if ( !values.TryGetValue( pair.Key, out var list ) ) values[pair.Key] = list = new List<FxCurve>();
                        list.AddRange( pair.Value );
                    }
                }

                foreach ( var pair in values )
                {
                    var target = pair.Key;
                    if ( layer.Masked.Contains( target ) ) continue;

                    var whole = !layer.Additive && !partial.Contains( target ) && counts[target] == states.Count && !layer.WeightChanges && ( layer.Index == 0 || layer.Weight >= 1f );
                    if ( whole )
                    {
                        target.Values.Clear();
                        target.Varies = false;
                    }
                    else target.AddValue( target.Default );

                    if ( layer.Additive ) target.Varies = true;
                    foreach ( var curve in pair.Value )
                    {
                        for ( var i = 0; i < curve.Times.Length; i++ ) target.AddValue( curve.At( i ) );
                    }
                }
            }

            foreach ( var target in reading.Targets.All )
            {
                if ( target.Kind == FxTargetKind.Parameter ) continue;
                var now = target.Current( reading.Targets );
                target.Kept = target.Varies || target.Values.Count != 1 || now == null || !target.Same( target.Values[0], now );
            }
        }

        // A mesh hidden by a scale of nothing would be baked as a point: it is exported at the size it is shown at
        private void Unhide( FxTarget target )
        {
            var now = target.Transform.localScale;
            if ( Mathf.Min( Mathf.Abs( now.x ), Mathf.Abs( now.y ), Mathf.Abs( now.z ) ) > 0.0001f ) return;

            var largest = target.Values.OrderByDescending( v => Mathf.Abs( v[0] * v[1] * v[2] ) ).First();
            if ( Mathf.Min( Mathf.Abs( largest[0] ), Mathf.Abs( largest[1] ), Mathf.Abs( largest[2] ) ) <= 0.0001f ) return;
            scaled.Add( new KeyValuePair<Transform, Vector3>( target.Transform, now ) );
            target.Transform.localScale = new Vector3( largest[0], largest[1], largest[2] );
        }

        private void ReadMaterials( HashSet<Renderer> seen, AvatarUse use )
        {
            var targets = reading.Targets;
            var worn = new Dictionary<Renderer, List<Material>>();
            foreach ( var renderer in seen ) worn[renderer] = renderer.sharedMaterials.Where( m => m != null ).Distinct().ToList();

            foreach ( var target in targets.All.Where( t => t.Kept && t.Kind == FxTargetKind.Slot ) )
            {
                foreach ( var value in target.Values )
                {
                    var material = targets.MaterialAt( value[0] );
                    if ( material == null ) continue;
                    if ( !worn[target.Renderer].Contains( material ) ) worn[target.Renderer].Add( material );
                    if ( !use.ExtraMaterials.Contains( material ) ) use.ExtraMaterials.Add( material );
                }
            }

            foreach ( var target in targets.All.Where( t => t.Kept && t.Kind == FxTargetKind.Material ) )
            {
                target.Kept = false;
                if ( !seen.Contains( target.Renderer ) ) continue;
                foreach ( var material in worn[target.Renderer] )
                {
                    if ( !FxTargets.TryRead( material, target.Name, out _ ) ) continue;
                    var mapped = MaterialConverter.MapAnimated( material, target.Name );
                    if ( mapped == null || mapped.Count == 0 ) continue;
                    use.AddMaterialProperty( material, target.Name );
                    foreach ( var output in mapped ) target.Outputs.Add( new KeyValuePair<Material, MaterialConverter.AnimatedParameter>( material, output ) );
                }

                if ( target.Outputs.Count == 0 ) continue;
                target.Kept = true;
                use.AnimatedMaterials.Add( target.Renderer );
            }
        }

        /// <summary>Writes the sections of the avatar's description a game plays them from.</summary>
        public void Write( JsonText json, ModelData model, TextureExporter textures, ExportReport report )
        {
            try
            {
                if ( reading != null ) new AnimatorWriter( reading, reach, model, data ).Write( json, menu, settings, Icon( textures ), report );
            }
            finally
            {
                // The copy is still to have its picture taken
                foreach ( var pair in scaled ) if ( pair.Key != null ) pair.Key.localScale = pair.Value;
                scaled.Clear();
            }
        }

        // An icon is a small texture of the avatar's own, once for all the entries that show it
        private static Func<Texture2D, int> Icon( TextureExporter textures )
        {
            var known = new Dictionary<Texture2D, int>();
            return icon =>
            {
                if ( icon == null ) return -1;
                if ( known.TryGetValue( icon, out var number ) ) return number;

                var reference = Mathf.Max( icon.width, icon.height ) <= IconSize ? textures.Export( icon, TextureKind.Color ) : Small( icon, textures );
                number = reference != null && reference.StartsWith( TextureExporter.BundleReference, StringComparison.Ordinal )
                    && int.TryParse( reference.Substring( 1 ), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var index ) ? index : -1;
                return known[icon] = number;
            };
        }

        private static string Small( Texture2D icon, TextureExporter textures )
        {
            var largest = Mathf.Max( icon.width, icon.height );
            var width = Mathf.Max( 4, icon.width * IconSize / largest );
            var height = Mathf.Max( 4, icon.height * IconSize / largest );

            // By halves, or most of the picture would be skipped over
            Texture source = icon;
            var stages = new List<RenderTexture>();
            var previous = RenderTexture.active;
            try
            {
                for ( var w = icon.width / 2; w > width && icon.height * w / icon.width > height; w /= 2 )
                {
                    var half = new RenderTexture( w, Mathf.Max( 4, icon.height * w / icon.width ), 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB );
                    stages.Add( half );
                    Graphics.Blit( source, half );
                    source = half;
                }

                var target = new RenderTexture( width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB ) { name = icon.name };
                stages.Add( target );
                Graphics.Blit( source, target );
                return textures.Export( target, TextureKind.Color );
            }
            finally
            {
                RenderTexture.active = previous;
                foreach ( var stage in stages )
                {
                    stage.Release();
                    UnityEngine.Object.DestroyImmediate( stage );
                }
            }
        }
    }
}
