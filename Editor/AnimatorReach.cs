using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor.Animations;
using UnityEngine;

namespace VRChatToSbox
{
    /// <summary>
    /// Works out which states a controller can ever be in, from the values its parameters can take: the ones the menu, the
    /// player's hands, contacts and the states themselves give them. What no value leads to is not exported, so an outfit
    /// whose menu entry was left out does not come along.
    /// </summary>
    internal sealed class FxReach
    {
        private readonly FxGraph graph;
        private bool changed;

        public FxReach( FxGraph graph )
        {
            this.graph = graph;
        }

        public FxParameter Parameter( string name )
        {
            if ( name == null ) name = "";
            if ( graph.Parameters.TryGetValue( name, out var parameter ) ) return parameter;

            // Named by a transition and not there: Unity reads it as nothing
            parameter = new FxParameter { Name = name };
            parameter.Add( 0f );
            return graph.Parameters[name] = parameter;
        }

        public void Run()
        {
            // Each round can only add values and states, and both run out
            do
            {
                changed = false;
                foreach ( var layer in graph.Layers )
                {
                    foreach ( var transition in layer.Any.Where( t => t.ToSelf || layer.States.Count > 1 ) )
                    {
                        if ( layer.States.Any( s => s.Reached ) ) Follow( transition );
                    }

                    // An avatar starts in the default state whatever the entry's conditions say: those are for coming back
                    var first = layer.Start;
                    while ( first is FxNode node ) first = node.Default;
                    if ( first != null ) Enter( first );
                }
            }
            while ( changed );

            foreach ( var layer in graph.Layers )
            {
                foreach ( var control in layer.States.Where( s => s.Reached ).SelectMany( s => s.Layers ) )
                {
                    var other = graph.Layers.FirstOrDefault( l => l.Index == control.Layer );
                    if ( other != null && other.Index > 0 ) other.WeightChanges = true;
                }
            }
        }

        private void Follow( FxTransition transition )
        {
            if ( Possible( transition.Conditions ) ) Enter( transition.To );
        }

        private readonly HashSet<FxNode> entered = new HashSet<FxNode>();

        private void Enter( FxPlace start )
        {
            var work = new Stack<FxPlace>();
            entered.Clear();
            var states = new HashSet<FxState>();
            work.Push( start );

            while ( work.Count > 0 )
            {
                var place = work.Pop();
                if ( place is FxNode node )
                {
                    if ( !entered.Add( node ) ) continue;
                    foreach ( var choice in node.Choices ) if ( choice.To != null && Possible( choice.Conditions ) ) work.Push( choice.To );
                    if ( node.Default != null && !node.Choices.Any( c => Always( c.Conditions ) ) ) work.Push( node.Default );
                }
                else if ( place is FxState state && states.Add( state ) )
                {
                    if ( !state.Reached )
                    {
                        state.Reached = true;
                        changed = true;
                    }

                    foreach ( var driver in state.Drivers ) Drive( driver );
                    Mark( state.Motion );
                    foreach ( var transition in state.Transitions ) if ( Possible( transition.Conditions ) ) work.Push( transition.To );
                }
            }
        }

        private void Drive( FxDriver driver )
        {
            var to = Parameter( driver.Name );
            switch ( driver.Kind )
            {
                case 0: changed |= to.Add( driver.Value ); break;
                case 1: changed |= to.AddAny(); break;
                case 2: changed |= to.AddAny(); break;
                case 3:
                    var from = Parameter( driver.Source );
                    if ( driver.Convert || from.Values == null ) changed |= to.AddAny();
                    else foreach ( var value in from.Values.ToArray() ) changed |= to.Add( value );
                    break;
            }
        }

        private void Mark( FxMotion motion )
        {
            if ( motion is FxClip clip )
            {
                foreach ( var curve in clip.Curves )
                {
                    if ( curve.Target.Kind != FxTargetKind.Parameter ) continue;
                    var parameter = Parameter( curve.Target.Name );
                    if ( curve.Values.Any( v => parameter.Normal( v ) != parameter.Default ) ) changed |= parameter.AddAny();
                }

                return;
            }

            if ( !( motion is FxTree tree ) ) return;
            MarkChildren( tree );
            foreach ( var child in tree.Children )
            {
                if ( child.Reached ) Mark( child.Motion );
            }
        }

        private void MarkChildren( FxTree tree )
        {
            if ( tree.Type == BlendTreeType.Direct )
            {
                foreach ( var child in tree.Children )
                {
                    var values = Parameter( child.Parameter ).Values;
                    child.Reached |= values == null || values.Any( v => v > 0f );
                }

                return;
            }

            var x = Parameter( tree.X ).Values;
            if ( tree.Type != BlendTreeType.Simple1D || x == null )
            {
                foreach ( var child in tree.Children ) child.Reached = true;
                return;
            }

            foreach ( var value in x )
            {
                var last = tree.Children.Count - 1;
                for ( var i = 0; i <= last; i++ )
                {
                    var at = tree.Children[i].Threshold;
                    var here = value == at || ( i == 0 && value < at ) || ( i == last && value > at )
                        || ( value < at && i > 0 && value > tree.Children[i - 1].Threshold )
                        || ( value > at && i < last && value < tree.Children[i + 1].Threshold );
                    if ( here ) tree.Children[i].Reached = true;
                }
            }
        }

        /// <summary>Whether some values of the parameters meet all the conditions.</summary>
        public bool Possible( FxCondition[] conditions )
        {
            for ( var i = 0; i < conditions.Length; i++ )
            {
                var name = conditions[i].Parameter;
                var values = Parameter( name ).Values;
                if ( values != null && !values.Any( v => conditions.All( c => c.Parameter != name || c.Holds( v ) ) ) ) return false;
            }

            return true;
        }

        /// <summary>Whether a condition holds whatever happens.</summary>
        public bool Always( FxCondition condition )
        {
            var values = Parameter( condition.Parameter ).Values;
            return values != null && values.All( condition.Holds );
        }

        private bool Always( FxCondition[] conditions ) => conditions.All( Always );

        /// <summary>The curves a motion can play, with whether it always writes their whole value.</summary>
        public static void Curves( FxMotion motion, bool whole, Dictionary<FxTarget, List<FxCurve>> curves, HashSet<FxTarget> partial )
        {
            if ( motion is FxClip clip )
            {
                foreach ( var curve in clip.Curves )
                {
                    if ( !curves.TryGetValue( curve.Target, out var list ) ) curves[curve.Target] = list = new List<FxCurve>();
                    list.Add( curve );
                    if ( !whole ) partial.Add( curve.Target );
                }
            }
            else if ( motion is FxTree tree )
            {
                var reached = tree.Children.Where( c => c.Reached ).ToList();
                var direct = tree.Type == BlendTreeType.Direct;
                var counts = new Dictionary<FxTarget, int>();
                foreach ( var child in reached )
                {
                    var own = new Dictionary<FxTarget, List<FxCurve>>();
                    Curves( child.Motion, whole && !direct, own, partial );
                    foreach ( var pair in own )
                    {
                        counts[pair.Key] = counts.TryGetValue( pair.Key, out var count ) ? count + 1 : 1;
                        if ( !curves.TryGetValue( pair.Key, out var list ) ) curves[pair.Key] = list = new List<FxCurve>();
                        list.AddRange( pair.Value );
                    }
                }

                // A child without it leaves a part of the value to the default
                foreach ( var pair in counts ) if ( pair.Value < reached.Count ) partial.Add( pair.Key );
            }
        }
    }
}
