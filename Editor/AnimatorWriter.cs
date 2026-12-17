using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor.Animations;
using UnityEngine;

namespace VRChatToSbox
{
    /// <summary>
    /// Writes the controller, the parameters and the menu into the avatar's description: only the layers that do something
    /// to what is exported, or that feed one that does. The format is in Documentation~/expressions.md.
    /// </summary>
    internal sealed class AnimatorWriter
    {
        // Two thresholds closer than this would be one in the description's six decimals
        private const float SmallestStep = 0.0001f;

        private readonly FxGraph graph;
        private readonly FxTargets targets;
        private readonly FxReach reach;
        private readonly ModelData model;
        private readonly AvatarData data;

        private readonly Dictionary<FxTarget, int> indexes = new Dictionary<FxTarget, int>();
        private readonly Dictionary<FxTarget, int> targetIds = new Dictionary<FxTarget, int>();
        private readonly List<FxTarget> writtenTargets = new List<FxTarget>();
        private readonly Dictionary<string, int> parameterIds = new Dictionary<string, int>( StringComparer.Ordinal );
        private readonly List<FxParameter> parameters = new List<FxParameter>();

        private readonly HashSet<string> relevant = new HashSet<string>( StringComparer.Ordinal );
        private readonly HashSet<FxLayer> kept = new HashSet<FxLayer>();
        private readonly Dictionary<FxLayer, HashSet<FxTarget>> outputs = new Dictionary<FxLayer, HashSet<FxTarget>>();
        private bool holds;

        private readonly Dictionary<FxMotion, int> motionIds = new Dictionary<FxMotion, int>();
        private readonly List<FxClip> clips = new List<FxClip>();
        private readonly List<FxTree> trees = new List<FxTree>();
        private readonly Dictionary<FxTree, List<FxChild>> children = new Dictionary<FxTree, List<FxChild>>();

        private readonly List<List<MenuEntry>> pages = new List<List<MenuEntry>>();
        private readonly Dictionary<MenuEntry, int> opened = new Dictionary<MenuEntry, int>();
        private int droppedEntries;

        public AnimatorWriter( FxReading reading, FxReach reach, ModelData model, AvatarData data )
        {
            graph = reading.Graph;
            targets = reading.Targets;
            this.reach = reach;
            this.model = model;
            this.data = data;
        }

        public void Write( JsonText json, MenuPage menu, ExportSettings settings, Func<Texture2D, int> icon, ExportReport report )
        {
            foreach ( var target in targets.All )
            {
                if ( !target.Kept || target.Kind == FxTargetKind.Parameter ) continue;
                var index = IndexOf( target );
                if ( index >= 0 ) indexes[target] = index;
            }

            // With every state writing defaults, a motion that writes nothing has no say either
            holds = graph.Layers.SelectMany( Reached ).Any( s => !s.WriteDefaults );
            FindLayers();

            var layers = graph.Layers.Where( kept.Contains ).ToList();
            foreach ( var state in layers.SelectMany( Reached ) ) AddMotion( state.Motion );

            // Trees are numbered after the clips, the ones inside another first
            for ( var i = 0; i < clips.Count; i++ ) motionIds[clips[i]] = i;
            for ( var i = 0; i < trees.Count; i++ ) motionIds[trees[i]] = clips.Count + i;

            json.OpenObject( "Animator" );

            // A state that keeps what it wrote keeps everybody's, even in a layer that does nothing else
            if ( graph.Layers.Any( l => !kept.Contains( l ) && Reached( l ).Any( s => !s.WriteDefaults ) ) ) json.Value( "Holds", true );
            WriteClips( json );
            WriteTrees( json );
            json.OpenArray( "Layers" );
            foreach ( var layer in layers ) WriteLayer( json, layer, layers );
            json.Close();

            // The targets and the parameters come last: they got their numbers as they were met
            WriteTargets( json );
            json.Close();

            AddPage( menu, settings );
            WriteMenus( json, icon );
            WriteParameters( json );

            report.Info( $"Animator written: {layers.Count} layers, {layers.Sum( l => Reached( l ).Count() )} states, {clips.Count} clips, {trees.Count} blend trees, " +
                $"{writtenTargets.Count} targets, {parameters.Count} parameters ({parameters.Count( IsSynced )} synced), {pages.Sum( p => p.Count( e => e.Type != "SubMenu" ) )} menu entries in {pages.Count} pages." );
            if ( droppedEntries > 0 ) report.Info( $"{droppedEntries} menu entries are left out: nothing they do is converted (poses, emotes and movement belong to the game)." );
            var outside = graph.Parameters.Values.Count( p => p.Expression && p.IsFixed );
            if ( outside > 0 ) report.Info( $"{outside} expression parameters stay at their default: nothing that is exported sets them (face tracking and other programs, entries left out)." );
        }

        private int IndexOf( FxTarget target )
        {
            switch ( target.Kind )
            {
                case FxTargetKind.Object: return model.Objects.IndexOf( target.Transform );
                case FxTargetKind.Renderer:
                case FxTargetKind.Slot:
                case FxTargetKind.Material: return model.MeshIndex( target.Renderer );
                case FxTargetKind.Morph: return model.MorphId( target.Renderer, target.Name );
                case FxTargetKind.Position:
                case FxTargetKind.Rotation:
                case FxTargetKind.Scale: return model.BoneIndex.TryGetValue( target.Transform, out var bone ) ? bone : -1;
                case FxTargetKind.PhysBone: return data.PhysBoneIndex( target.Component );
                case FxTargetKind.Contact: return data.ContactIndex( target.Component );
                case FxTargetKind.Constraint:
                case FxTargetKind.ConstraintWeight:
                case FxTargetKind.ConstraintFreeze:
                case FxTargetKind.ConstraintSource: return data.ConstraintIndex( target.Component );
                default: return -1;
            }
        }

        private static IEnumerable<FxState> Reached( FxLayer layer ) => layer.States.Where( s => s.Reached );

        private HashSet<FxTarget> Outputs( FxLayer layer )
        {
            if ( outputs.TryGetValue( layer, out var set ) ) return set;
            var curves = new Dictionary<FxTarget, List<FxCurve>>();
            var partial = new HashSet<FxTarget>();
            foreach ( var state in Reached( layer ) ) FxReach.Curves( state.Motion, true, curves, partial );
            set = layer.HasOutput ? new HashSet<FxTarget>( curves.Keys.Where( t => !layer.Masked.Contains( t ) ) ) : new HashSet<FxTarget>();
            return outputs[layer] = set;
        }

        // From the layers that change something exported, back through the parameters they read to what sets those
        private void FindLayers()
        {
            bool changed;
            do
            {
                changed = false;
                foreach ( var layer in graph.Layers )
                {
                    if ( !kept.Contains( layer ) && Matters( layer ) ) changed |= kept.Add( layer );
                }

                foreach ( var name in kept.SelectMany( Reads ).ToList() ) changed |= relevant.Add( name ?? "" );
            }
            while ( changed );
        }

        private bool Matters( FxLayer layer )
        {
            if ( Outputs( layer ).Any( IsWritten ) ) return true;

            foreach ( var state in Reached( layer ) )
            {
                if ( state.Eyes != 0 || state.Mouth != 0 ) return true;
                if ( state.Drivers.Any( Matters ) ) return true;
                if ( state.Layers.Any( c => kept.Any( l => l.Index == c.Layer && l.Index > 0 ) ) ) return true;
            }

            return false;
        }

        private bool Matters( FxDriver driver ) => relevant.Contains( driver.Name ) && !reach.Parameter( driver.Name ).IsFixed;

        private bool IsWritten( FxTarget target )
        {
            return target.Kind == FxTargetKind.Parameter ? relevant.Contains( target.Name ) && !reach.Parameter( target.Name ).IsFixed : indexes.ContainsKey( target );
        }

        private IEnumerable<string> Reads( FxLayer layer )
        {
            var transitions = layer.Any.Concat( Reached( layer ).SelectMany( s => s.Transitions ) ).Concat( Nodes( layer ).SelectMany( n => n.Choices ) );
            foreach ( var transition in transitions )
            {
                if ( !reach.Possible( transition.Conditions ) ) continue;
                foreach ( var condition in transition.Conditions ) if ( !reach.Always( condition ) ) yield return condition.Parameter;
            }

            foreach ( var state in Reached( layer ) )
            {
                foreach ( var name in new[] { state.SpeedParameter, state.TimeParameter, state.OffsetParameter } ) if ( name != null ) yield return name;
                foreach ( var driver in state.Drivers ) if ( driver.Kind == 3 && Matters( driver ) ) yield return driver.Source;
                foreach ( var name in Reads( state.Motion ) ) yield return name;
            }
        }

        private IEnumerable<string> Reads( FxMotion motion )
        {
            if ( !( motion is FxTree tree ) ) yield break;
            if ( tree.Type != BlendTreeType.Direct )
            {
                yield return tree.X;
                if ( tree.Type != BlendTreeType.Simple1D ) yield return tree.Y;
            }

            foreach ( var child in tree.Children )
            {
                if ( !child.Reached ) continue;

                // Tools gather unrelated toggles in one tree: one that writes nothing here is not there either
                if ( tree.Type == BlendTreeType.Direct )
                {
                    if ( !holds && !tree.Normalized && !HasCurves( child.Motion ) ) continue;
                    yield return child.Parameter;
                }

                foreach ( var name in Reads( child.Motion ) ) yield return name;
            }
        }

        private List<FxNode> Nodes( FxLayer layer )
        {
            var found = new List<FxNode>();
            var work = new Stack<FxPlace>();
            work.Push( layer.Start );
            foreach ( var transition in layer.Any.Concat( Reached( layer ).SelectMany( s => s.Transitions ) ) )
            {
                if ( reach.Possible( transition.Conditions ) ) work.Push( transition.To );
            }

            while ( work.Count > 0 )
            {
                if ( !( work.Pop() is FxNode node ) || found.Contains( node ) ) continue;
                found.Add( node );
                foreach ( var choice in node.Choices ) if ( choice.To != null && reach.Possible( choice.Conditions ) ) work.Push( choice.To );
                if ( node.Default != null ) work.Push( node.Default );
            }

            return found;
        }

        // Whether a motion says something, or only how long it takes
        private bool HasCurves( FxMotion motion )
        {
            if ( motion is FxClip clip ) return clip.Curves.Any( c => IsWritten( c.Target ) );
            return motion is FxTree tree && tree.Children.Any( c => c.Reached && HasCurves( c.Motion ) );
        }

        private void AddMotion( FxMotion motion )
        {
            if ( motion == null || motionIds.ContainsKey( motion ) ) return;
            motionIds[motion] = -1;
            if ( motion is FxClip clip )
            {
                clips.Add( clip );
                return;
            }

            // The positions of a 2D tree's motions decide the weights of the others: those stay, empty or not
            var tree = (FxTree)motion;
            var direct = tree.Type == BlendTreeType.Direct;
            var plane = !direct && tree.Type != BlendTreeType.Simple1D;
            children[tree] = tree.Children.Where( c => plane || ( c.Reached && ( !direct || holds || tree.Normalized || HasCurves( c.Motion ) ) ) ).ToList();
            foreach ( var child in children[tree] ) if ( child.Reached ) AddMotion( child.Motion );
            trees.Add( tree );
        }

        private int MotionId( FxMotion motion ) => motion != null && motionIds.TryGetValue( motion, out var id ) ? id : -1;

        private int ParameterId( string name )
        {
            name = name ?? "";
            if ( parameterIds.TryGetValue( name, out var id ) ) return id;
            parameterIds[name] = id = parameters.Count;
            parameters.Add( reach.Parameter( name ) );
            return id;
        }

        private int TargetId( FxTarget target )
        {
            if ( targetIds.TryGetValue( target, out var id ) ) return id;
            targetIds[target] = id = writtenTargets.Count;
            writtenTargets.Add( target );
            return id;
        }

        /// <summary>A value as the description has it: the game's axes and units, its numbers for the materials.</summary>
        private float[] Convert( FxTarget target, float[] v )
        {
            switch ( target.Kind )
            {
                case FxTargetKind.Morph: return new[] { v[0] / FrameWeight( target ) };
                case FxTargetKind.Slot:
                    // The materials are converted by now. One that is not among them is never shown
                    var material = targets.MaterialAt( v[0] );
                    return new[] { material != null ? (float)model.Materials.IndexOf( material ) : -1f };
                case FxTargetKind.Position:
                    var position = BoneSpace.Position( model, target.Transform, new Vector3( v[0], v[1], v[2] ) );
                    return new[] { position.x, position.y, position.z };
                case FxTargetKind.Scale:
                    var scale = BoneSpace.Scale( target.Transform, new Vector3( v[0], v[1], v[2] ) );
                    return new[] { scale.x, scale.y, scale.z };
                case FxTargetKind.Rotation:
                    var rotation = BoneSpace.Rotation( model, target.Transform, new Quaternion( v[0], v[1], v[2], v[3] ) );
                    return new[] { rotation.x, rotation.y, rotation.z, rotation.w };
                default: return v;
            }
        }

        private static float FrameWeight( FxTarget target )
        {
            var mesh = ( (SkinnedMeshRenderer)target.Component ).sharedMesh;
            var shape = mesh.GetBlendShapeIndex( target.Name );
            var weight = shape >= 0 ? mesh.GetBlendShapeFrameWeight( shape, mesh.GetBlendShapeFrameCount( shape ) - 1 ) : 100f;
            return Mathf.Abs( weight ) > 0.0001f ? weight : 100f;
        }

        private void WriteTargets( JsonText json )
        {
            json.OpenArray( "Targets" );
            foreach ( var target in writtenTargets )
            {
                var isParameter = target.Kind == FxTargetKind.Parameter;
                json.OpenObject( null );
                json.Value( "Kind", (int)target.Kind );
                json.Value( "Index", isParameter ? ParameterId( target.Name ) : indexes[target] );
                var sub = target.Kind == FxTargetKind.Constraint && target.Name != "enabled" ? 1 : target.Sub;
                if ( sub != 0 ) json.Value( "Sub", sub );
                json.Floats( "Default", isParameter ? new[] { reach.Parameter( target.Name ).Default } : Convert( target, target.Default ) );
                if ( target.Outputs.Count > 0 ) WriteOutputs( json, target );
                json.Close();
            }

            json.Close();
        }

        private void WriteOutputs( JsonText json, FxTarget target )
        {
            json.OpenArray( "Outputs" );
            foreach ( var output in target.Outputs )
            {
                var material = model.Materials.IndexOf( output.Key );
                if ( material < 0 ) continue;
                json.OpenObject( null );
                json.Value( "Material", material );
                json.Value( "Key", output.Value.Key );
                json.Value( "Component", output.Value.Component );
                json.Value( "Scale", output.Value.Scale );
                json.Value( "Offset", output.Value.Offset );
                json.Close();
            }

            json.Close();
        }

        private void WriteClips( JsonText json )
        {
            json.OpenArray( "Clips" );
            foreach ( var clip in clips )
            {
                json.OpenObject( null );
                json.Value( "Length", clip.Length );
                if ( clip.Loop ) json.Value( "Loop", true );

                var constant = clip.Curves.Where( c => c.IsConstant && IsWritten( c.Target ) ).ToList();
                if ( constant.Count > 0 )
                {
                    json.Ints( "Fixed", constant.Select( c => TargetId( c.Target ) ).ToList() );
                    json.Floats( "Values", constant.SelectMany( c => Convert( c.Target, c.At( 0 ) ) ).ToList() );
                }

                var moving = clip.Curves.Where( c => !c.IsConstant && IsWritten( c.Target ) ).ToList();
                if ( moving.Count > 0 )
                {
                    json.OpenArray( "Curves" );
                    foreach ( var curve in moving )
                    {
                        json.OpenObject( null );
                        json.Value( "Target", TargetId( curve.Target ) );
                        json.Floats( "Times", curve.Times );
                        json.Floats( "Values", Enumerable.Range( 0, curve.Times.Length ).SelectMany( i => Convert( curve.Target, curve.At( i ) ) ).ToList() );
                        json.Close();
                    }

                    json.Close();
                }

                json.Close();
            }

            json.Close();
        }

        private void WriteTrees( JsonText json )
        {
            json.OpenArray( "Trees" );
            foreach ( var tree in trees )
            {
                var direct = tree.Type == BlendTreeType.Direct;
                var line = tree.Type == BlendTreeType.Simple1D;
                json.OpenObject( null );
                json.Value( "Type", tree.Type.ToString() );
                if ( !direct ) json.Value( "X", ParameterId( tree.X ) );
                if ( !direct && !line ) json.Value( "Y", ParameterId( tree.Y ) );
                if ( tree.Normalized ) json.Value( "Normalized", true );

                json.OpenArray( "Children" );
                var before = float.NegativeInfinity;
                var written = float.NegativeInfinity;
                foreach ( var child in children[tree] )
                {
                    json.OpenObject( null );
                    json.Value( "Motion", child.Reached ? MotionId( child.Motion ) : -1 );
                    if ( child.Speed != 1f ) json.Value( "Speed", child.Speed );
                    if ( direct ) json.Value( "Parameter", ParameterId( child.Parameter ) );
                    else if ( line )
                    {
                        // A tool that wants a switch puts two thresholds as close as numbers go: kept apart here
                        var at = child.Threshold;
                        if ( at > before && at < written + SmallestStep ) at = written + SmallestStep;
                        before = child.Threshold;
                        written = at;
                        json.Value( "X", at );
                    }
                    else
                    {
                        json.Value( "X", child.Position.x );
                        json.Value( "Y", child.Position.y );
                    }

                    json.Close();
                }

                json.Close();
                json.Close();
            }

            json.Close();
        }

        private void WriteLayer( JsonText json, FxLayer layer, List<FxLayer> layers )
        {
            var states = Reached( layer ).ToList();
            var nodes = Nodes( layer );

            // A state by its number, and past the last one the points where state machines are entered and left
            int Place( FxPlace place )
            {
                if ( place is FxState state ) return states.IndexOf( state );
                var node = place is FxNode point ? nodes.IndexOf( point ) : -1;
                return node >= 0 ? states.Count + node : -1;
            }

            json.OpenObject( null );
            json.Value( "Weight", layer.Weight );
            if ( layer.Index == 0 ) json.Value( "First", true );
            if ( layer.Additive ) json.Value( "Additive", true );
            var masked = layer.Masked.Where( targetIds.ContainsKey ).Select( t => targetIds[t] ).ToList();
            if ( masked.Count > 0 ) json.Ints( "Masked", masked );
            json.Value( "Start", Place( layer.Start ) );

            json.OpenArray( "States" );
            foreach ( var state in states ) WriteState( json, state, layers, Place );
            json.Close();

            if ( layer.Any.Count > 0 ) WriteTransitions( json, "Any", layer.Any, Place );

            json.OpenArray( "Nodes" );
            foreach ( var node in nodes )
            {
                json.OpenObject( null );
                json.Value( "Default", Place( node.Default ) );
                WriteTransitions( json, "Choices", node.Choices, Place );
                json.Close();
            }

            json.Close();
            json.Close();
        }

        private void WriteState( JsonText json, FxState state, List<FxLayer> layers, Func<FxPlace, int> place )
        {
            json.OpenObject( null );
            json.Value( "Motion", MotionId( state.Motion ) );
            if ( !state.WriteDefaults ) json.Value( "Holds", true );
            if ( state.Speed != 1f ) json.Value( "Speed", state.Speed );
            if ( state.SpeedParameter != null ) json.Value( "SpeedParameter", ParameterId( state.SpeedParameter ) );
            if ( state.TimeParameter != null ) json.Value( "TimeParameter", ParameterId( state.TimeParameter ) );
            if ( state.Offset != 0f ) json.Value( "Offset", state.Offset );
            if ( state.OffsetParameter != null ) json.Value( "OffsetParameter", ParameterId( state.OffsetParameter ) );
            if ( state.Eyes != 0 ) json.Value( "Eyes", state.Eyes );
            if ( state.Mouth != 0 ) json.Value( "Mouth", state.Mouth );

            var drivers = state.Drivers.Where( Matters ).ToList();
            if ( drivers.Count > 0 )
            {
                json.OpenArray( "Drivers" );
                foreach ( var driver in drivers ) WriteDriver( json, driver );
                json.Close();
            }

            var controls = state.Layers.Where( c => layers.Any( l => l.Index == c.Layer && l.Index > 0 ) ).ToList();
            if ( controls.Count > 0 )
            {
                json.OpenArray( "Layers" );
                foreach ( var control in controls )
                {
                    json.OpenObject( null );
                    json.Value( "Layer", layers.FindIndex( l => l.Index == control.Layer ) );
                    json.Value( "Weight", control.Weight );
                    json.Value( "Time", control.Time );
                    json.Close();
                }

                json.Close();
            }

            if ( state.Transitions.Count > 0 ) WriteTransitions( json, "Transitions", state.Transitions, place );
            json.Close();
        }

        private void WriteTransitions( JsonText json, string name, List<FxTransition> transitions, Func<FxPlace, int> place )
        {
            json.OpenArray( name );
            foreach ( var transition in transitions )
            {
                var to = place( transition.To );
                if ( to < 0 || !reach.Possible( transition.Conditions ) ) continue;

                json.OpenObject( null );
                json.Value( "To", to );

                // Each condition is three numbers. One that always holds is left out
                var conditions = new List<float>();
                foreach ( var condition in transition.Conditions )
                {
                    if ( reach.Always( condition ) ) continue;
                    conditions.Add( ParameterId( condition.Parameter ) );
                    conditions.Add( (int)condition.Mode );
                    conditions.Add( condition.Threshold );
                }

                if ( conditions.Count > 0 ) json.Floats( "If", conditions );
                if ( transition.HasExitTime )
                {
                    json.Value( "HasExit", true );
                    json.Value( "Exit", transition.ExitTime );
                }

                if ( transition.Duration > 0f )
                {
                    json.Value( "Duration", transition.Duration );
                    if ( !transition.FixedDuration ) json.Value( "Relative", true );
                }

                if ( transition.Offset != 0f ) json.Value( "Offset", transition.Offset );
                if ( transition.Interruption != TransitionInterruptionSource.None ) json.Value( "Interruption", (int)transition.Interruption );
                if ( transition.Ordered ) json.Value( "Ordered", true );
                if ( !transition.ToSelf ) json.Value( "NotToSelf", true );
                json.Close();
            }

            json.Close();
        }

        private void WriteDriver( JsonText json, FxDriver driver )
        {
            json.OpenObject( null );
            json.Value( "Kind", driver.Kind );
            json.Value( "To", ParameterId( driver.Name ) );
            if ( driver.LocalOnly ) json.Value( "Local", true );
            if ( driver.Kind == 2 )
            {
                json.Value( "Min", driver.Min );
                json.Value( "Max", driver.Max );
                json.Value( "Chance", driver.Chance );
                if ( driver.NoRepeat ) json.Value( "NoRepeat", true );
            }
            else if ( driver.Kind == 3 )
            {
                json.Value( "From", ParameterId( driver.Source ) );
                if ( driver.Convert ) json.Floats( "Range", new[] { driver.From.x, driver.From.y, driver.To.x, driver.To.y } );
            }
            else json.Value( "Value", driver.Value );

            json.Close();
        }

        private static bool IsSynced( FxParameter parameter ) => parameter.Expression && parameter.Synced && !parameter.IsFixed;

        private void WriteParameters( JsonText json )
        {
            json.OpenArray( "Parameters" );
            foreach ( var parameter in parameters )
            {
                json.OpenObject( null );
                json.Value( "Name", parameter.Name );
                json.Value( "Type", parameter.Type.ToString() );
                json.Value( "Default", parameter.Default );
                if ( IsSynced( parameter ) ) json.Value( "Synced", true );
                if ( parameter.Expression && parameter.Saved && !parameter.IsFixed ) json.Value( "Saved", true );
                json.Close();
            }

            json.Close();
        }

        // Keeps the entries that do something, and the pages that still have one. -1 for a page that is left empty
        private int AddPage( MenuPage page, ExportSettings settings )
        {
            var number = pages.Count;
            var entries = new List<MenuEntry>();
            pages.Add( entries );

            foreach ( var entry in Flat( page ) )
            {
                if ( entry.IsAdult || entry.GoesBack || settings.IsExcluded( entry.Path ) ) continue;
                if ( entry.Type != "SubMenu" )
                {
                    if ( entry.Parameters.Any( relevant.Contains ) ) entries.Add( entry );
                    else droppedEntries++;
                    continue;
                }

                var sub = entry.Page != null ? AddPage( entry.Page, settings ) : -1;
                if ( sub < 0 ) continue;
                opened[entry] = sub;
                entries.Add( entry );
            }

            if ( entries.Count > 0 || number == 0 ) return number;
            pages.RemoveRange( number, pages.Count - number );
            return -1;
        }

        // The game's menu scrolls: a page that was cut in several is one again
        private static IEnumerable<MenuEntry> Flat( MenuPage page )
        {
            foreach ( var entry in page.Entries )
            {
                if ( !entry.IsNextPage ) yield return entry;
                else foreach ( var next in Flat( entry.Page ) ) yield return next;
            }
        }

        private void WriteMenus( JsonText json, Func<Texture2D, int> icon )
        {
            json.OpenArray( "Menus" );
            foreach ( var entries in pages )
            {
                json.OpenObject( null );
                json.OpenArray( "Controls" );
                foreach ( var entry in entries )
                {
                    json.OpenObject( null );
                    json.Value( "Name", MenuReader.Clean( entry.Name ).Length > 0 ? entry.Name : entry.Shown );
                    json.Value( "Type", entry.Type );
                    if ( relevant.Contains( entry.Parameter ) )
                    {
                        ParameterId( entry.Parameter );
                        json.Value( "Parameter", entry.Parameter );
                        json.Value( "Value", entry.Value );
                    }

                    if ( opened.TryGetValue( entry, out var page ) ) json.Value( "Menu", page );
                    if ( entry.Axes.Count > 0 )
                    {
                        foreach ( var axis in entry.Axes ) if ( relevant.Contains( axis ) ) ParameterId( axis );
                        json.Strings( "Axes", entry.Axes );
                        json.Strings( "Labels", entry.Labels );
                    }

                    var picture = icon( entry.Icon );
                    if ( picture >= 0 ) json.Value( "Icon", picture );
                    json.Close();
                }

                json.Close();
                json.Close();
            }

            json.Close();
        }
    }
}
