using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace VRChatToSbox
{
    /// <summary>
    /// Puts the copy of the avatar in the state it has in VRChat when nothing is toggled: the FX controller is played for
    /// a few seconds with every parameter at its default, so objects, blend shapes and material slots that the avatar's
    /// toggles drive end where a fresh load of the avatar leaves them. Without it an avatar exports with every outfit
    /// that is merely enabled in the scene.
    /// </summary>
    internal static class AnimatorDefaults
    {
        private const float SimulatedSeconds = 6f;
        private const float Step = 0.1f;

        public static void Apply( GameObject avatar, ExportReport report )
        {
            var animator = avatar.GetComponent<Animator>();
            if ( animator == null ) return;

            // Read before anything moves: what the avatar is like then is what the controller falls back to
            FxReading reading;
            try { reading = FxReading.Of( avatar ); }
            catch ( Exception e )
            {
                report.Warn( $"The avatar's FX controller could not be read ({e.GetType().Name}: {e.Message}): it is exported as it is in the scene." );
                return;
            }

            if ( reading == null ) return;

            // The pose must stay the one the model is exported in, whatever the controller holds
            var kept = new List<KeyValuePair<Transform, Pose>>();
            var scales = new List<Vector3>();
            Keep( avatar.transform, kept, scales );
            foreach ( HumanBodyBones bone in Enum.GetValues( typeof( HumanBodyBones ) ) )
            {
                if ( bone == HumanBodyBones.LastBone || !animator.isHuman ) continue;
                var transform = animator.GetBoneTransform( bone );
                if ( transform != null ) Keep( transform, kept, scales );
            }

            try
            {
                animator.enabled = true;
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                animator.runtimeAnimatorController = reading.Controller;
                animator.Rebind();

                var play = new Playing( animator, reading.Graph );
                foreach ( var parameter in reading.Graph.Parameters.Values ) play.Set( parameter.Name, parameter.Default );

                // As its wearer sees it first: what the states set by themselves is often set by their game alone. Then as
                // the other players see it, with the values they got from there
                play.Set( "IsLocal", 1f );
                play.Run( SimulatedSeconds * 0.5f, true );
                play.Set( "IsLocal", 0f );
                play.Run( SimulatedSeconds, false );

                report.Info( $"The FX controller '{reading.Controller.name}' was played to its resting state ({animator.layerCount} layers, {reading.Graph.Parameters.Count} parameters at their default)." );
            }
            catch ( Exception e )
            {
                report.Warn( $"The avatar's default toggles could not be applied ({e.GetType().Name}: {e.Message}): it is exported as it is in the scene." );
            }

            for ( var i = 0; i < kept.Count; i++ )
            {
                var transform = kept[i].Key;
                if ( transform == null ) continue;
                transform.localPosition = kept[i].Value.position;
                transform.localRotation = kept[i].Value.rotation;
                transform.localScale = scales[i];
            }
        }

        private static void Keep( Transform transform, List<KeyValuePair<Transform, Pose>> kept, List<Vector3> scales )
        {
            kept.Add( new KeyValuePair<Transform, Pose>( transform, new Pose( transform.localPosition, transform.localRotation ) ) );
            scales.Add( transform.localScale );
        }

        /// <summary>
        /// Plays the controller, and does what its parameter drivers would: VRChat runs those, nothing does in the editor.
        /// </summary>
        private sealed class Playing
        {
            private readonly Animator animator;
            private readonly Dictionary<string, AnimatorControllerParameterType> types = new Dictionary<string, AnimatorControllerParameterType>( StringComparer.Ordinal );
            private readonly Dictionary<string, float> others = new Dictionary<string, float>( StringComparer.Ordinal );
            private readonly Dictionary<int, FxState>[] states;
            private readonly int[] current;

            public Playing( Animator animator, FxGraph graph )
            {
                this.animator = animator;
                foreach ( var parameter in animator.parameters ) types[parameter.name] = parameter.type;

                states = new Dictionary<int, FxState>[animator.layerCount];
                current = new int[animator.layerCount];
                foreach ( var layer in graph.Layers )
                {
                    if ( layer.Index >= states.Length || !layer.States.Any( s => s.Drivers.Count > 0 ) ) continue;
                    states[layer.Index] = new Dictionary<int, FxState>();
                    foreach ( var state in layer.States ) states[layer.Index][Animator.StringToHash( state.Path )] = state;
                }
            }

            public void Set( string name, float value )
            {
                if ( !types.TryGetValue( name, out var type ) )
                {
                    others[name] = value;
                    return;
                }

                switch ( type )
                {
                    case AnimatorControllerParameterType.Bool: animator.SetBool( name, value != 0f ); break;
                    case AnimatorControllerParameterType.Int: animator.SetInteger( name, Mathf.RoundToInt( value ) ); break;
                    case AnimatorControllerParameterType.Float: animator.SetFloat( name, value ); break;
                    case AnimatorControllerParameterType.Trigger: if ( value != 0f ) animator.SetTrigger( name ); else animator.ResetTrigger( name ); break;
                }
            }

            private float Get( string name )
            {
                if ( !types.TryGetValue( name ?? "", out var type ) ) return others.TryGetValue( name ?? "", out var value ) ? value : 0f;
                return type == AnimatorControllerParameterType.Float ? animator.GetFloat( name ) : type == AnimatorControllerParameterType.Int ? animator.GetInteger( name ) : animator.GetBool( name ) ? 1f : 0f;
            }

            public void Run( float seconds, bool local )
            {
                animator.Update( 0f );
                Drive( local );
                for ( var time = 0f; time < seconds; time += Step )
                {
                    animator.Update( Step );
                    Drive( local );
                }
            }

            private void Drive( bool local )
            {
                for ( var i = 0; i < states.Length; i++ )
                {
                    if ( states[i] == null ) continue;

                    // A state is entered as soon as the transition to it starts
                    var info = animator.IsInTransition( i ) ? animator.GetNextAnimatorStateInfo( i ) : animator.GetCurrentAnimatorStateInfo( i );
                    if ( info.fullPathHash == current[i] ) continue;
                    current[i] = info.fullPathHash;
                    if ( !states[i].TryGetValue( current[i], out var state ) ) continue;

                    foreach ( var driver in state.Drivers )
                    {
                        if ( driver.LocalOnly && !local ) continue;
                        if ( driver.Kind == 0 ) Set( driver.Name, driver.Value );
                        else if ( driver.Kind == 1 ) Set( driver.Name, Get( driver.Name ) + driver.Value );
                        else if ( driver.Kind == 3 )
                        {
                            var value = Get( driver.Source );
                            if ( driver.Convert && driver.From.x != driver.From.y ) value = Mathf.Lerp( driver.To.x, driver.To.y, ( value - driver.From.x ) / ( driver.From.y - driver.From.x ) );
                            Set( driver.Name, value );
                        }
                    }
                }
            }
        }
    }
}
