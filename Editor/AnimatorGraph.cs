using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEditor.Animations;
using UnityEngine;

namespace VRChatToSbox
{
    /// <summary>A parameter of the FX controller, of the expressions or of both.</summary>
    internal sealed class FxParameter
    {
        public string Name;
        public AnimatorControllerParameterType Type = AnimatorControllerParameterType.Float;
        public float Default;
        public bool InController;

        /// <summary>The creator's expression parameters have it: the menu can set it.</summary>
        public bool Expression;
        public bool Synced;
        public bool Saved;

        /// <summary>Every value it can take, null when it can take any.</summary>
        public HashSet<float> Values = new HashSet<float>();

        public bool IsFixed => Values != null && Values.Count == 1;

        /// <summary>Notes a value something gives it. Whether it is a new one.</summary>
        public bool Add( float value )
        {
            if ( Values == null ) return false;
            if ( !Values.Add( Normal( value ) ) ) return false;
            if ( Values.Count > 64 ) Values = null;
            return true;
        }

        public bool AddAny()
        {
            if ( Values == null ) return false;
            if ( Type == AnimatorControllerParameterType.Bool || Type == AnimatorControllerParameterType.Trigger )
            {
                var zero = Add( 0f );
                return Add( 1f ) || zero;
            }

            Values = null;
            return true;
        }

        public float Normal( float value )
        {
            switch ( Type )
            {
                case AnimatorControllerParameterType.Bool:
                case AnimatorControllerParameterType.Trigger: return value != 0f ? 1f : 0f;
                case AnimatorControllerParameterType.Int: return Mathf.Round( value );
                default: return value;
            }
        }
    }

    internal sealed class FxCondition
    {
        public string Parameter;
        public AnimatorConditionMode Mode;
        public float Threshold;

        public bool Holds( float value )
        {
            switch ( Mode )
            {
                case AnimatorConditionMode.If: return value != 0f;
                case AnimatorConditionMode.IfNot: return value == 0f;
                case AnimatorConditionMode.Greater: return value > Threshold;
                case AnimatorConditionMode.Less: return value < Threshold;
                case AnimatorConditionMode.Equals: return value == Threshold;
                case AnimatorConditionMode.NotEqual: return value != Threshold;
                default: return false;
            }
        }
    }

    /// <summary>Where a transition goes: a state, or the point where a state machine is entered or left.</summary>
    internal abstract class FxPlace { }

    internal sealed class FxNode : FxPlace
    {
        public readonly List<FxTransition> Choices = new List<FxTransition>();
        public FxPlace Default;
    }

    internal sealed class FxTransition
    {
        public FxPlace To;
        public FxCondition[] Conditions = new FxCondition[0];
        public bool HasExitTime;
        public float ExitTime;
        public float Duration;
        public bool FixedDuration;
        public float Offset;
        public TransitionInterruptionSource Interruption;
        public bool Ordered;
        public bool ToSelf = true;
    }

    internal sealed class FxDriver
    {
        public int Kind;
        public string Name;
        public string Source;
        public float Value;
        public float Min;
        public float Max;
        public float Chance;
        public bool NoRepeat;
        public bool Convert;
        public Vector2 From;
        public Vector2 To;
        public bool LocalOnly;
    }

    internal sealed class FxLayerControl
    {
        public int Layer;
        public float Weight;
        public float Time;
    }

    internal sealed class FxState : FxPlace
    {
        public string Name;

        /// <summary>The layer's name and the machines down to it, as Unity names a state.</summary>
        public string Path;
        public FxMotion Motion;
        public float Speed = 1f;
        public string SpeedParameter;
        public string TimeParameter;
        public float Offset;
        public string OffsetParameter;
        public bool WriteDefaults;
        public readonly List<FxTransition> Transitions = new List<FxTransition>();
        public readonly List<FxDriver> Drivers = new List<FxDriver>();
        public readonly List<FxLayerControl> Layers = new List<FxLayerControl>();

        /// <summary>What the tracking control asks for: 0 no change, 1 tracking, 2 animation.</summary>
        public int Eyes;
        public int Mouth;

        /// <summary>It can be entered with the values the parameters can take.</summary>
        public bool Reached;
    }

    internal abstract class FxMotion { }

    internal sealed class FxClip : FxMotion
    {
        public AnimationClip Source;
        public float Length = 1f;
        public bool Loop;
        public readonly List<FxCurve> Curves = new List<FxCurve>();
    }

    internal sealed class FxChild
    {
        public FxMotion Motion;
        public Vector2 Position;
        public float Threshold;
        public string Parameter;
        public float Speed = 1f;

        /// <summary>Some values of the parameters give it a weight.</summary>
        public bool Reached;
    }

    internal sealed class FxTree : FxMotion
    {
        public BlendTreeType Type;
        public string X;
        public string Y;
        public bool Normalized;
        public readonly List<FxChild> Children = new List<FxChild>();
    }

    internal sealed class FxLayer
    {
        public string Name;

        /// <summary>Its place in the controller, which layer controls speak of.</summary>
        public int Index;
        public float Weight;
        public bool Additive;
        public AvatarMask Mask;
        public readonly List<FxState> States = new List<FxState>();
        public readonly List<FxTransition> Any = new List<FxTransition>();
        public FxPlace Start;

        /// <summary>The targets its avatar mask keeps from it.</summary>
        public readonly HashSet<FxTarget> Masked = new HashSet<FxTarget>();

        /// <summary>Some state in reach changes its weight.</summary>
        public bool WeightChanges;

        public bool HasOutput => Index == 0 || Weight > 0f || WeightChanges;
    }

    /// <summary>
    /// An animator controller read into plain objects: the layers with their states, where each transition leads once the
    /// state machines are unfolded, and the motions.
    /// </summary>
    internal sealed class FxGraph
    {
        // A controller is a tool's output as often as a person's: what is read of one is bounded all the same
        private const int MaxStates = 20000;
        private const int MaxDepth = 32;

        public readonly List<FxLayer> Layers = new List<FxLayer>();
        public readonly Dictionary<string, FxParameter> Parameters = new Dictionary<string, FxParameter>( StringComparer.Ordinal );
        public readonly FxTargets Targets;
        public string Name;

        private readonly Dictionary<AnimationClip, AnimationClip> overrides = new Dictionary<AnimationClip, AnimationClip>();
        private readonly Dictionary<Motion, FxMotion> motions = new Dictionary<Motion, FxMotion>();
        private int stateCount;

        public FxGraph( RuntimeAnimatorController source, FxTargets targets )
        {
            Targets = targets;
            Name = source.name;

            for ( var i = 0; source is AnimatorOverrideController replaced && i < 8; i++ )
            {
                var pairs = new List<KeyValuePair<AnimationClip, AnimationClip>>();
                replaced.GetOverrides( pairs );
                foreach ( var pair in pairs )
                {
                    if ( pair.Key != null && pair.Value != null && !overrides.ContainsKey( pair.Key ) ) overrides[pair.Key] = pair.Value;
                }

                source = replaced.runtimeAnimatorController;
            }

            if ( !( source is AnimatorController controller ) ) return;

            foreach ( var parameter in controller.parameters )
            {
                if ( Parameters.ContainsKey( parameter.name ) ) continue;
                var value = parameter.type == AnimatorControllerParameterType.Float ? parameter.defaultFloat
                    : parameter.type == AnimatorControllerParameterType.Int ? parameter.defaultInt
                    : parameter.defaultBool ? 1f : 0f;
                Parameters[parameter.name] = new FxParameter { Name = parameter.name, Type = parameter.type, Default = value, InController = true };
            }

            targets.IsParameter = name => Parameters.TryGetValue( name, out var p ) && p.InController && p.Type == AnimatorControllerParameterType.Float ? (float?)p.Default : null;

            var layers = controller.layers;
            for ( var i = 0; i < layers.Length; i++ ) Layers.Add( ReadLayer( layers, i ) );
        }

        private FxLayer ReadLayer( AnimatorControllerLayer[] layers, int index )
        {
            var source = layers[index];
            var layer = new FxLayer
            {
                Name = source.name,
                Index = index,
                Weight = index == 0 ? 1f : Mathf.Clamp01( source.defaultWeight ),
                Additive = index > 0 && source.blendingMode == AnimatorLayerBlendingMode.Additive,
                Mask = source.avatarMask,
            };

            // A synced layer has another layer's states with motions of its own
            var synced = source.syncedLayerIndex >= 0 && source.syncedLayerIndex < layers.Length && source.syncedLayerIndex != index;
            var machine = synced ? layers[source.syncedLayerIndex].stateMachine : source.stateMachine;
            if ( machine == null ) return layer;

            var reader = new MachineReader( this, layer, synced ? source : null );
            reader.Read( machine, layer.Name );
            return layer;
        }

        private sealed class MachineReader
        {
            private readonly FxGraph graph;
            private readonly FxLayer layer;
            private readonly AnimatorControllerLayer synced;
            private readonly Dictionary<AnimatorState, FxState> states = new Dictionary<AnimatorState, FxState>();
            private readonly Dictionary<AnimatorStateMachine, FxNode> entries = new Dictionary<AnimatorStateMachine, FxNode>();
            private readonly Dictionary<AnimatorStateMachine, FxNode> exits = new Dictionary<AnimatorStateMachine, FxNode>();
            private readonly List<(AnimatorState, AnimatorStateMachine)> all = new List<(AnimatorState, AnimatorStateMachine)>();
            private readonly List<AnimatorStateMachine> machines = new List<AnimatorStateMachine>();

            public MachineReader( FxGraph graph, FxLayer layer, AnimatorControllerLayer synced )
            {
                this.graph = graph;
                this.layer = layer;
                this.synced = synced;
            }

            public void Read( AnimatorStateMachine root, string path )
            {
                Collect( root, path, new StateMachineBehaviour[0], 0 );
                layer.Start = entries[root];

                // Left by its exit, the layer starts again
                exits[root].Default = entries[root];

                foreach ( var machine in machines )
                {
                    var entry = entries[machine];
                    foreach ( var transition in Heard( machine.entryTransitions ) ) entry.Choices.Add( Choice( transition, machine ) );
                    if ( machine.defaultState != null && states.TryGetValue( machine.defaultState, out var first ) ) entry.Default = first;

                    foreach ( var child in machine.stateMachines )
                    {
                        if ( child.stateMachine == null || !exits.TryGetValue( child.stateMachine, out var exit ) ) continue;
                        foreach ( var transition in Heard( machine.GetStateMachineTransitions( child.stateMachine ) ) ) exit.Choices.Add( Choice( transition, machine ) );
                        exit.Default = entry;
                    }

                    foreach ( var transition in Heard( machine.anyStateTransitions ) ) AddTransition( layer.Any, transition, machine );
                }

                foreach ( var (source, machine) in all )
                {
                    foreach ( var transition in Heard( source.transitions ) ) AddTransition( states[source].Transitions, transition, machine );
                }
            }

            private void Collect( AnimatorStateMachine machine, string path, StateMachineBehaviour[] inherited, int depth )
            {
                if ( depth > MaxDepth || entries.ContainsKey( machine ) ) return;
                entries[machine] = new FxNode();
                exits[machine] = new FxNode();
                machines.Add( machine );

                // What is on a state machine is called for each state in it
                var behaviours = inherited.Concat( machine.behaviours ?? new StateMachineBehaviour[0] ).ToArray();
                foreach ( var child in machine.states )
                {
                    var source = child.state;
                    if ( source == null || states.ContainsKey( source ) || ++graph.stateCount > MaxStates ) continue;

                    var motion = synced != null ? synced.GetOverrideMotion( source ) ?? source.motion : source.motion;
                    var own = synced != null ? synced.GetOverrideBehaviours( source ) ?? source.behaviours : source.behaviours;
                    var state = new FxState
                    {
                        Name = source.name,
                        Path = path + "." + source.name,
                        Motion = graph.ReadMotion( motion, 0 ),
                        Speed = source.speed,
                        SpeedParameter = source.speedParameterActive ? source.speedParameter : null,
                        TimeParameter = source.timeParameterActive ? source.timeParameter : null,
                        Offset = source.cycleOffset,
                        OffsetParameter = source.cycleOffsetParameterActive ? source.cycleOffsetParameter : null,
                        WriteDefaults = source.writeDefaultValues,
                    };

                    foreach ( var behaviour in behaviours.Concat( own ?? new StateMachineBehaviour[0] ) ) ReadBehaviour( state, behaviour );
                    states[source] = state;
                    all.Add( (source, machine) );
                    layer.States.Add( state );
                }

                foreach ( var child in machine.stateMachines )
                {
                    if ( child.stateMachine != null ) Collect( child.stateMachine, path + "." + child.stateMachine.name, behaviours, depth + 1 );
                }
            }

            // Solo leaves only the transitions that have it, mute takes one out
            private static IEnumerable<T> Heard<T>( T[] transitions ) where T : AnimatorTransitionBase
            {
                if ( transitions == null ) return Enumerable.Empty<T>();
                var solo = transitions.Any( t => t != null && t.solo );
                return transitions.Where( t => t != null && !t.mute && ( !solo || t.solo ) );
            }

            private FxPlace Destination( AnimatorTransitionBase transition, AnimatorStateMachine machine )
            {
                if ( transition.isExit ) return exits[machine];
                if ( transition.destinationState != null ) return states.TryGetValue( transition.destinationState, out var state ) ? state : null;
                if ( transition.destinationStateMachine != null ) return entries.TryGetValue( transition.destinationStateMachine, out var entry ) ? entry : null;
                return null;
            }

            private static FxCondition[] Conditions( AnimatorTransitionBase transition )
            {
                return transition.conditions.Select( c => new FxCondition { Parameter = c.parameter, Mode = c.mode, Threshold = c.threshold } ).ToArray();
            }

            private FxTransition Choice( AnimatorTransitionBase transition, AnimatorStateMachine machine )
            {
                return new FxTransition { To = Destination( transition, machine ), Conditions = Conditions( transition ) };
            }

            private void AddTransition( List<FxTransition> to, AnimatorStateTransition source, AnimatorStateMachine machine )
            {
                // Unity never takes a transition that has neither a condition nor an exit time
                var conditions = Conditions( source );
                if ( conditions.Length == 0 && !source.hasExitTime ) return;

                var place = Destination( source, machine );
                if ( place == null ) return;
                to.Add( new FxTransition
                {
                    To = place,
                    Conditions = conditions,
                    HasExitTime = source.hasExitTime,
                    ExitTime = source.exitTime,
                    Duration = Mathf.Max( 0f, source.duration ),
                    FixedDuration = source.hasFixedDuration,
                    Offset = source.offset,
                    Interruption = source.interruptionSource,
                    Ordered = source.orderedInterruption,
                    ToSelf = source.canTransitionToSelf,
                } );
            }
        }

        private static void ReadBehaviour( FxState state, StateMachineBehaviour behaviour )
        {
            if ( behaviour == null ) return;
            var type = behaviour.GetType().Name;

            if ( type == "VRCAvatarParameterDriver" )
            {
                if ( !( Reflect.Get( behaviour, "parameters" ) is IEnumerable entries ) ) return;
                var local = Reflect.Get( behaviour, "localOnly", false );
                foreach ( var entry in entries )
                {
                    var name = Reflect.Get<string>( entry, "name" );
                    if ( string.IsNullOrEmpty( name ) ) continue;
                    state.Drivers.Add( new FxDriver
                    {
                        Kind = Array.IndexOf( new[] { "Set", "Add", "Random", "Copy" }, Reflect.EnumName( entry, "type", "Set" ) ),
                        Name = name,
                        Source = Reflect.Get<string>( entry, "source" ) ?? "",
                        Value = Reflect.Get( entry, "value", 0f ),
                        Min = Reflect.Get( entry, "valueMin", 0f ),
                        Max = Reflect.Get( entry, "valueMax", 1f ),
                        Chance = Reflect.Get( entry, "chance", 1f ),
                        NoRepeat = Reflect.Get( entry, "preventRepeats", false ),
                        Convert = Reflect.Get( entry, "convertRange", false ),
                        From = new Vector2( Reflect.Get( entry, "sourceMin", 0f ), Reflect.Get( entry, "sourceMax", 1f ) ),
                        To = new Vector2( Reflect.Get( entry, "destMin", 0f ), Reflect.Get( entry, "destMax", 1f ) ),
                        LocalOnly = local,
                    } );
                }
            }
            else if ( type == "VRCAnimatorTrackingControl" )
            {
                state.Eyes = Tracking( behaviour, "trackingEyes", state.Eyes );
                state.Mouth = Tracking( behaviour, "trackingMouth", state.Mouth );
            }
            else if ( type == "VRCAnimatorLayerControl" && Reflect.EnumName( behaviour, "playable", "" ) == "FX" )
            {
                state.Layers.Add( new FxLayerControl
                {
                    Layer = Reflect.Get( behaviour, "layer", 0 ),
                    Weight = Mathf.Clamp01( Reflect.Get( behaviour, "goalWeight", 0f ) ),
                    Time = Mathf.Max( 0f, Reflect.Get( behaviour, "blendDuration", 0f ) ),
                } );
            }
        }

        private static int Tracking( object behaviour, string field, int before )
        {
            var name = Reflect.EnumName( behaviour, field, "NoChange" );
            return name == "Tracking" ? 1 : name == "Animation" ? 2 : before;
        }

        private FxMotion ReadMotion( Motion source, int depth )
        {
            if ( source == null || depth > MaxDepth ) return null;
            if ( source is AnimationClip clip && overrides.TryGetValue( clip, out var replaced ) ) source = replaced;
            if ( motions.TryGetValue( source, out var known ) ) return known;

            if ( source is AnimationClip leaf ) return motions[source] = Targets.ReadClip( leaf );
            if ( !( source is BlendTree blend ) ) return null;

            var tree = new FxTree
            {
                Type = blend.blendType,
                X = blend.blendParameter,
                Y = blend.blendParameterY,
            };

            if ( tree.Type == BlendTreeType.Direct )
            {
                using ( var serialized = new UnityEditor.SerializedObject( blend ) )
                {
                    tree.Normalized = serialized.FindProperty( "m_NormalizedBlendValues" )?.boolValue ?? false;
                }
            }

            foreach ( var child in blend.children )
            {
                // Unity blends the others as if it were not there
                if ( child.motion == null ) continue;
                tree.Children.Add( new FxChild
                {
                    Motion = ReadMotion( child.motion, depth + 1 ),
                    Position = child.position,
                    Threshold = child.threshold,
                    Parameter = child.directBlendParameter,

                    // Unity only looks at it for a clip
                    Speed = child.motion is BlendTree ? 1f : child.timeScale,
                } );
            }

            if ( tree.Type == BlendTreeType.Simple1D )
            {
                var sorted = tree.Children.OrderBy( c => c.Threshold ).ToList();
                tree.Children.Clear();
                tree.Children.AddRange( sorted );
            }

            return motions[source] = tree;
        }
    }
}
