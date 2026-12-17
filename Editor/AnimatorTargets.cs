using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace VRChatToSbox
{
    /// <summary>What an animation changes. The numbers are the ones of the exported description.</summary>
    internal enum FxTargetKind
    {
        Object = 0,
        Renderer = 1,
        Morph = 2,
        Material = 3,
        Slot = 4,
        Position = 5,
        Rotation = 6,
        Scale = 7,
        PhysBone = 8,
        Contact = 9,
        Constraint = 10,
        ConstraintWeight = 11,
        ConstraintFreeze = 12,
        ConstraintSource = 13,
        Parameter = 14,
    }

    /// <summary>One thing of the avatar that animations change: a blend shape, an object's switch, a position...</summary>
    internal sealed class FxTarget
    {
        public FxTargetKind Kind;
        public Transform Transform;
        public Component Component;

        /// <summary>The blend shape, the material property or the parameter.</summary>
        public string Name;

        /// <summary>The material slot, or the constraint's source.</summary>
        public int Sub;

        /// <summary>Its value before any animation ran: what Unity writes where nothing else does.</summary>
        public float[] Default;

        /// <summary>What it can come to be, beside every number between two of them. Null values: anything.</summary>
        public readonly List<float[]> Values = new List<float[]>();
        public bool Varies;

        /// <summary>Something in reach changes it, and the avatar has it.</summary>
        public bool Kept;

        /// <summary>What a material property is in the converted materials, for each material its mesh can have.</summary>
        public readonly List<KeyValuePair<Material, MaterialConverter.AnimatedParameter>> Outputs = new List<KeyValuePair<Material, MaterialConverter.AnimatedParameter>>();

        public Renderer Renderer => Component as Renderer;

        public int Width => Kind == FxTargetKind.Rotation ? 4 : Kind == FxTargetKind.Position || Kind == FxTargetKind.Scale ? 3 : 1;

        public void AddValue( float[] value )
        {
            foreach ( var known in Values ) if ( Same( known, value ) ) return;
            if ( Values.Count < 64 ) Values.Add( value );
            else Varies = true;
        }

        public bool Same( float[] a, float[] b )
        {
            var tolerance = Tolerance;
            if ( Kind == FxTargetKind.Rotation ) return Mathf.Abs( a[0] * b[0] + a[1] * b[1] + a[2] * b[2] + a[3] * b[3] ) > 0.9999995f;
            for ( var i = 0; i < a.Length; i++ ) if ( Mathf.Abs( a[i] - b[i] ) > tolerance ) return false;
            return true;
        }

        /// <summary>The difference nobody sees, in Unity's numbers.</summary>
        public float Tolerance
        {
            get
            {
                switch ( Kind )
                {
                    case FxTargetKind.Morph: return 0.05f;
                    case FxTargetKind.Position: return 0.00002f;
                    case FxTargetKind.Rotation: return 0.0003f;
                    case FxTargetKind.Scale: return 0.0003f;
                    default: return 0.0005f;
                }
            }
        }

        /// <summary>How it is on the avatar now. Null where that cannot be told.</summary>
        public float[] Current( FxTargets targets )
        {
            switch ( Kind )
            {
                case FxTargetKind.Object: return new[] { Transform.gameObject.activeSelf ? 1f : 0f };
                case FxTargetKind.Position: return new[] { Transform.localPosition.x, Transform.localPosition.y, Transform.localPosition.z };
                case FxTargetKind.Scale: return new[] { Transform.localScale.x, Transform.localScale.y, Transform.localScale.z };
                case FxTargetKind.Rotation: return new[] { Transform.localRotation.x, Transform.localRotation.y, Transform.localRotation.z, Transform.localRotation.w };
                case FxTargetKind.Renderer: return new[] { Renderer.enabled ? 1f : 0f };
                case FxTargetKind.Morph:
                    var skinned = (SkinnedMeshRenderer)Component;
                    var shape = skinned.sharedMesh.GetBlendShapeIndex( Name );
                    return new[] { shape >= 0 ? skinned.GetBlendShapeWeight( shape ) : 0f };
                case FxTargetKind.Slot:
                    var materials = Renderer.sharedMaterials;
                    return new[] { Sub < materials.Length ? targets.MaterialNumber( materials[Sub] ) : -1f };
                case FxTargetKind.Material:
                    foreach ( var material in Renderer.sharedMaterials )
                    {
                        if ( material != null && FxTargets.TryRead( material, Name, out var value ) ) return new[] { value };
                    }

                    return null;
                case FxTargetKind.PhysBone:
                case FxTargetKind.Contact: return new[] { !( Component is Behaviour on ) || on.enabled ? 1f : 0f };
                case FxTargetKind.Constraint: return new[] { Reflect.Get( Component, Name, true ) ? 1f : 0f };
                case FxTargetKind.ConstraintFreeze: return new[] { Reflect.Get( Component, "FreezeToWorld", false ) ? 1f : 0f };
                case FxTargetKind.ConstraintWeight: return new[] { Reflect.Get( Component, Component is UnityEngine.Animations.IConstraint ? "weight" : "GlobalWeight", 1f ) };
                case FxTargetKind.ConstraintSource:
                    if ( Component is UnityEngine.Animations.IConstraint unity ) return Sub < unity.sourceCount ? new[] { unity.GetSource( Sub ).weight } : null;
                    var source = Reflect.Get( Component, "Sources" ) is System.Collections.IEnumerable sources ? sources.Cast<object>().ElementAtOrDefault( Sub ) : null;
                    return source != null ? new[] { Reflect.Get( source, "Weight", 0f ) } : null;
                default: return Default;
            }
        }
    }

    /// <summary>The values a clip gives one target, as points joined by straight lines. One point: it never changes.</summary>
    internal sealed class FxCurve
    {
        public FxTarget Target;
        public float[] Times;

        /// <summary>The target's width for each time.</summary>
        public float[] Values;

        public bool IsConstant => Times.Length == 1;

        public float[] At( int point )
        {
            var width = Target.Width;
            var value = new float[width];
            Array.Copy( Values, point * width, value, 0, width );
            return value;
        }
    }

    /// <summary>
    /// Finds what the curves of animation clips move on the avatar, and remembers how that was before anything was played.
    /// </summary>
    internal sealed class FxTargets
    {
        private const float SamplesPerSecond = 60f;
        private const int MaxSamples = 3600;

        public readonly List<FxTarget> All = new List<FxTarget>();

        /// <summary>The materials that clips put on the meshes, and the ones those have: a slot's value is a place here.</summary>
        public readonly List<Material> Materials = new List<Material>();

        /// <summary>The controller's default for a Float parameter, null for what is not one.</summary>
        public Func<string, float?> IsParameter;

        public int Muscles;
        public int Adult;
        public int Unbound;
        public readonly SortedDictionary<string, int> Unsupported = new SortedDictionary<string, int>( StringComparer.Ordinal );

        private readonly Transform root;
        private readonly Dictionary<string, Transform> paths = new Dictionary<string, Transform>( StringComparer.Ordinal );
        private readonly Dictionary<(FxTargetKind, int, string, int), FxTarget> known = new Dictionary<(FxTargetKind, int, string, int), FxTarget>();
        private readonly HashSet<Transform> posed = new HashSet<Transform>();

        public FxTargets( GameObject avatar )
        {
            root = avatar.transform;

            // The game animates the body: its bones, and what carries them, are not for the controller
            var animator = avatar.GetComponent<Animator>();
            if ( animator == null || !animator.isHuman ) return;
            foreach ( HumanBodyBones bone in Enum.GetValues( typeof( HumanBodyBones ) ) )
            {
                if ( bone == HumanBodyBones.LastBone || bone == HumanBodyBones.LeftEye || bone == HumanBodyBones.RightEye || bone == HumanBodyBones.Jaw ) continue;
                var transform = animator.GetBoneTransform( bone );
                if ( transform != null ) posed.Add( transform );
            }

            var hips = animator.GetBoneTransform( HumanBodyBones.Hips );
            for ( var t = hips != null ? hips.parent : null; t != null && t != root; t = t.parent ) posed.Add( t );
        }

        public Transform Root => root;

        public float MaterialNumber( Material material )
        {
            if ( material == null ) return -1f;
            var index = Materials.IndexOf( material );
            if ( index >= 0 ) return index;
            Materials.Add( material );
            return Materials.Count - 1;
        }

        public Material MaterialAt( float number )
        {
            var index = Mathf.RoundToInt( number );
            return index >= 0 && index < Materials.Count ? Materials[index] : null;
        }

        public Transform Find( string path )
        {
            if ( string.IsNullOrEmpty( path ) ) return root;
            if ( !paths.TryGetValue( path, out var transform ) ) paths[path] = transform = root.Find( path );
            return transform;
        }

        public FxClip ReadClip( AnimationClip clip )
        {
            var settings = AnimationUtility.GetAnimationClipSettings( clip );
            var result = new FxClip { Source = clip, Length = Mathf.Max( 0f, clip.length ), Loop = settings.loopTime };
            var curves = new Dictionary<FxTarget, AnimationCurve[]>();
            var eulers = new Dictionary<FxTarget, AnimationCurve[]>();
            var order = new List<FxTarget>();

            foreach ( var binding in AnimationUtility.GetCurveBindings( clip ) )
            {
                var target = Resolve( binding, out var channel, out var euler );
                if ( target == null ) continue;
                var curve = AnimationUtility.GetEditorCurve( clip, binding );
                if ( curve == null || curve.length == 0 ) continue;

                var into = euler ? eulers : curves;
                if ( !into.TryGetValue( target, out var channels ) )
                {
                    into[target] = channels = new AnimationCurve[euler ? 3 : target.Width];
                    if ( !order.Contains( target ) ) order.Add( target );
                }

                channels[channel] = curve;
            }

            foreach ( var target in order )
            {
                var euler = eulers.TryGetValue( target, out var channels );
                if ( !euler ) channels = curves[target];
                result.Curves.Add( Sample( target, channels, euler, result.Length, settings.startTime ) );
            }

            foreach ( var binding in AnimationUtility.GetObjectReferenceCurveBindings( clip ) )
            {
                var target = ResolveSlot( binding );
                var keys = target != null ? AnimationUtility.GetObjectReferenceCurve( clip, binding ) : null;
                if ( keys == null || keys.Length == 0 ) continue;
                result.Curves.Add( new FxCurve
                {
                    Target = target,
                    Times = keys.Select( k => k.time ).ToArray(),
                    Values = keys.Select( k => MaterialNumber( k.value as Material ) ).ToArray(),
                } );
            }

            return result;
        }

        private FxTarget Target( FxTargetKind kind, Transform transform, Component component, string name = "", int sub = 0 )
        {
            var key = (kind, component != null ? component.GetInstanceID() : transform != null ? transform.GetInstanceID() : 0, name, sub);
            if ( known.TryGetValue( key, out var target ) ) return target;

            target = new FxTarget { Kind = kind, Transform = transform, Component = component, Name = name, Sub = sub };
            target.Default = kind == FxTargetKind.Parameter ? new[] { IsParameter( name ) ?? 0f } : target.Current( this );
            if ( target.Default == null ) target = null;
            else All.Add( target );
            return known[key] = target;
        }

        private FxTarget Resolve( EditorCurveBinding binding, out int channel, out bool euler )
        {
            channel = 0;
            euler = false;
            var property = binding.propertyName;

            if ( binding.type == typeof( Animator ) )
            {
                if ( binding.path.Length == 0 && IsParameter( property ) != null )
                {
                    if ( !ContentFilter.IsAdult( property ) ) return Target( FxTargetKind.Parameter, null, null, property );
                    Adult++;
                }
                else Muscles++;

                return null;
            }

            var transform = Find( binding.path );
            if ( transform == null )
            {
                Unbound++;
                return null;
            }

            if ( ContentFilter.IsAdult( transform, root ) || ContentFilter.IsAdult( property ) )
            {
                Adult++;
                return null;
            }

            if ( binding.type == typeof( GameObject ) )
            {
                if ( property == "m_IsActive" && transform != root ) return Target( FxTargetKind.Object, transform, null );
                return null;
            }

            if ( binding.type == typeof( Transform ) )
            {
                if ( transform == root ) return null;
                channel = property.Length > 2 ? "xyzw".IndexOf( property[property.Length - 1] ) : -1;
                if ( channel < 0 ) return null;
                if ( property.StartsWith( "m_LocalScale", StringComparison.Ordinal ) ) return Target( FxTargetKind.Scale, transform, null );
                if ( posed.Contains( transform ) )
                {
                    Muscles++;
                    return null;
                }

                if ( property.StartsWith( "m_LocalPosition", StringComparison.Ordinal ) ) return Target( FxTargetKind.Position, transform, null );
                if ( property.StartsWith( "m_LocalRotation", StringComparison.Ordinal ) ) return Target( FxTargetKind.Rotation, transform, null );
                if ( !property.StartsWith( "localEuler", StringComparison.Ordinal ) ) return null;
                euler = true;
                return Target( FxTargetKind.Rotation, transform, null );
            }

            var component = typeof( Component ).IsAssignableFrom( binding.type ) ? transform.GetComponent( binding.type ) : null;
            if ( component == null )
            {
                Unbound++;
                return null;
            }

            if ( component is SkinnedMeshRenderer || component is MeshRenderer )
            {
                if ( property == "m_Enabled" ) return Target( FxTargetKind.Renderer, transform, component );
                if ( property.StartsWith( "blendShape.", StringComparison.Ordinal ) && component is SkinnedMeshRenderer skinned )
                {
                    var shape = property.Substring( "blendShape.".Length );
                    if ( skinned.sharedMesh != null && skinned.sharedMesh.GetBlendShapeIndex( shape ) >= 0 ) return Target( FxTargetKind.Morph, transform, component, shape );
                    Unbound++;
                    return null;
                }

                if ( property.StartsWith( "material.", StringComparison.Ordinal ) ) return Target( FxTargetKind.Material, transform, component, property.Substring( "material.".Length ) );
                return null;
            }

            var type = component.GetType();
            if ( Has( type, "VRCPhysBoneBase" ) && property == "m_Enabled" ) return Target( FxTargetKind.PhysBone, transform, component );
            if ( Has( type, "ContactBase" ) && property == "m_Enabled" ) return Target( FxTargetKind.Contact, transform, component );
            if ( Has( type, "VRCConstraintBase" ) )
            {
                if ( property == "m_Enabled" ) return Target( FxTargetKind.Constraint, transform, component, "enabled" );
                if ( property == "IsActive" ) return Target( FxTargetKind.Constraint, transform, component, "IsActive" );
                if ( property == "GlobalWeight" ) return Target( FxTargetKind.ConstraintWeight, transform, component );
                if ( property == "FreezeToWorld" ) return Target( FxTargetKind.ConstraintFreeze, transform, component );
                if ( property.StartsWith( "Sources.source", StringComparison.Ordinal ) && property.EndsWith( ".Weight", StringComparison.Ordinal ) )
                {
                    return Source( transform, component, property.Substring( 14, property.Length - 14 - 7 ) );
                }
            }
            else if ( component is UnityEngine.Animations.IConstraint )
            {
                if ( property == "m_Enabled" ) return Target( FxTargetKind.Constraint, transform, component, "enabled" );
                if ( property == "m_Active" ) return Target( FxTargetKind.Constraint, transform, component, "constraintActive" );
                if ( property == "m_Weight" ) return Target( FxTargetKind.ConstraintWeight, transform, component );
                const string start = "m_Sources.Array.data[";
                if ( property.StartsWith( start, StringComparison.Ordinal ) && property.EndsWith( "].weight", StringComparison.Ordinal ) )
                {
                    return Source( transform, component, property.Substring( start.Length, property.Length - start.Length - 8 ) );
                }
            }

            var label = type.Name + "." + ( property.IndexOf( '.' ) is var dot && dot > 0 ? property.Substring( 0, dot ) : property );
            Unsupported[label] = Unsupported.TryGetValue( label, out var count ) ? count + 1 : 1;
            return null;
        }

        private FxTarget Source( Transform transform, Component component, string number )
        {
            if ( !int.TryParse( number, NumberStyles.None, CultureInfo.InvariantCulture, out var index ) || index > 255 ) return null;
            return Target( FxTargetKind.ConstraintSource, transform, component, "", index );
        }

        private FxTarget ResolveSlot( EditorCurveBinding binding )
        {
            const string start = "m_Materials.Array.data[";
            var transform = Find( binding.path );
            var renderer = transform != null && typeof( Renderer ).IsAssignableFrom( binding.type ) ? transform.GetComponent( binding.type ) as Renderer : null;
            if ( renderer == null || !binding.propertyName.StartsWith( start, StringComparison.Ordinal ) )
            {
                if ( transform == null || renderer == null ) Unbound++;
                return null;
            }

            if ( ContentFilter.IsAdult( transform, root ) )
            {
                Adult++;
                return null;
            }

            var number = binding.propertyName.Substring( start.Length ).TrimEnd( ']' );
            if ( !int.TryParse( number, NumberStyles.None, CultureInfo.InvariantCulture, out var slot ) || slot >= renderer.sharedMaterials.Length ) return null;
            return Target( FxTargetKind.Slot, transform, renderer, "", slot );
        }

        private static bool Has( Type type, string name )
        {
            for ( ; type != null; type = type.BaseType ) if ( type.Name == name ) return true;
            return false;
        }

        /// <summary>A material's property as an animation names it: "_Color.r", "_MainTex_ST.z", "_Metallic".</summary>
        public static bool TryRead( Material material, string property, out float value )
        {
            value = 0f;
            var name = property;
            var channel = -1;
            if ( property.Length > 2 && property[property.Length - 2] == '.' )
            {
                var letter = property[property.Length - 1];
                channel = "rgba".IndexOf( letter );
                if ( channel < 0 ) channel = "xyzw".IndexOf( letter );
                if ( channel >= 0 ) name = property.Substring( 0, property.Length - 2 );
            }

            if ( name.EndsWith( "_ST", StringComparison.Ordinal ) )
            {
                var texture = name.Substring( 0, name.Length - 3 );
                if ( channel < 0 || !material.HasProperty( texture ) ) return false;
                value = channel < 2 ? material.GetTextureScale( texture )[channel] : material.GetTextureOffset( texture )[channel - 2];
                return true;
            }

            if ( !material.HasProperty( name ) ) return false;
            if ( channel >= 0 )
            {
                var colour = "rgba".IndexOf( property[property.Length - 1] ) >= 0;
                value = colour ? material.GetColor( name )[channel] : material.GetVector( name )[channel];
            }
            else value = material.GetFloat( name );
            return true;
        }

        /// <summary>Points joined by straight lines that stay within what nobody sees of the curves.</summary>
        private static FxCurve Sample( FxTarget target, AnimationCurve[] channels, bool euler, float length, float start )
        {
            var width = target.Width;
            var moving = channels.Any( c => c != null && !IsFlat( c ) );
            var times = new List<float> { 0f };

            if ( moving )
            {
                var breaks = new SortedSet<float> { 0f, length };
                foreach ( var channel in channels )
                {
                    if ( channel == null ) continue;
                    var keys = channel.keys;
                    for ( var i = 0; i < keys.Length; i++ )
                    {
                        var time = keys[i].time - start;
                        if ( time <= 0f || time >= length ) continue;
                        breaks.Add( time );

                        // A value that jumps is held until just before
                        if ( i > 0 && ( float.IsInfinity( keys[i - 1].outTangent ) || float.IsInfinity( keys[i].inTangent ) ) ) breaks.Add( Mathf.Max( 0f, time - 0.0005f ) );
                    }

                    if ( keys.Length > 1 && float.IsInfinity( keys[keys.Length - 2].outTangent ) && Mathf.Abs( keys[keys.Length - 1].time - start - length ) < 0.0001f ) breaks.Add( Mathf.Max( 0f, length - 0.0005f ) );
                }

                var rate = Mathf.Min( SamplesPerSecond, MaxSamples / length );
                var points = breaks.ToArray();
                times.Clear();
                for ( var i = 0; i + 1 < points.Length; i++ )
                {
                    var steps = Mathf.Max( 1, Mathf.CeilToInt( ( points[i + 1] - points[i] ) * rate ) );
                    for ( var s = 0; s < steps; s++ ) times.Add( Mathf.Lerp( points[i], points[i + 1], (float)s / steps ) );
                }

                times.Add( length );
            }

            var values = new float[times.Count * width];
            var basis = euler ? target.Transform.localEulerAngles : Vector3.zero;
            var last = Quaternion.identity;
            for ( var i = 0; i < times.Count; i++ )
            {
                var time = times[i] + start;
                if ( euler )
                {
                    var angles = basis;
                    for ( var c = 0; c < 3; c++ ) if ( channels[c] != null ) angles[c] = channels[c].Evaluate( time );
                    var turned = Quaternion.Euler( angles );
                    if ( i > 0 && Quaternion.Dot( turned, last ) < 0f ) turned = new Quaternion( -turned.x, -turned.y, -turned.z, -turned.w );
                    last = turned;
                    for ( var c = 0; c < 4; c++ ) values[i * 4 + c] = turned[c];
                    continue;
                }

                for ( var c = 0; c < width; c++ ) values[i * width + c] = channels[c] != null ? channels[c].Evaluate( time ) : target.Default[c];
            }

            var curve = new FxCurve { Target = target, Times = times.ToArray(), Values = values };
            Reduce( curve );
            return curve;
        }

        private static bool IsFlat( AnimationCurve curve )
        {
            var keys = curve.keys;
            for ( var i = 1; i < keys.Length; i++ )
            {
                if ( keys[i].value != keys[0].value ) return false;
                if ( !float.IsInfinity( keys[i - 1].outTangent ) && keys[i - 1].outTangent != 0f ) return false;
                if ( !float.IsInfinity( keys[i].inTangent ) && keys[i].inTangent != 0f ) return false;
            }

            return true;
        }

        // Keeps the two ends, then the point that is furthest from the line between two kept ones, until none is far
        private static void Reduce( FxCurve curve )
        {
            var count = curve.Times.Length;
            if ( count < 2 ) return;

            var width = curve.Target.Width;
            var low = float.MaxValue;
            var high = float.MinValue;
            foreach ( var value in curve.Values ) { low = Mathf.Min( low, value ); high = Mathf.Max( high, value ); }
            var tolerance = Mathf.Max( curve.Target.Tolerance, curve.Target.Kind == FxTargetKind.Rotation ? 0f : ( high - low ) * 0.002f );

            var kept = new bool[count];
            kept[0] = kept[count - 1] = true;
            var work = new Stack<(int, int)>();
            work.Push( (0, count - 1) );
            while ( work.Count > 0 )
            {
                var (from, to) = work.Pop();
                var worst = tolerance;
                var at = -1;
                for ( var i = from + 1; i < to; i++ )
                {
                    var part = ( curve.Times[i] - curve.Times[from] ) / ( curve.Times[to] - curve.Times[from] );
                    for ( var c = 0; c < width; c++ )
                    {
                        var line = Mathf.Lerp( curve.Values[from * width + c], curve.Values[to * width + c], part );
                        var off = Mathf.Abs( line - curve.Values[i * width + c] );
                        if ( off <= worst ) continue;
                        worst = off;
                        at = i;
                    }
                }

                if ( at < 0 ) continue;
                kept[at] = true;
                work.Push( (from, at) );
                work.Push( (at, to) );
            }

            var times = new List<float>();
            var values = new List<float>();
            for ( var i = 0; i < count; i++ )
            {
                if ( !kept[i] ) continue;
                times.Add( curve.Times[i] );
                for ( var c = 0; c < width; c++ ) values.Add( curve.Values[i * width + c] );
            }

            if ( times.Count == 2 )
            {
                var flat = true;
                for ( var c = 0; c < width; c++ ) flat &= Mathf.Abs( values[c] - values[width + c] ) <= curve.Target.Tolerance * 0.1f;
                if ( flat )
                {
                    times.RemoveAt( 1 );
                    values.RemoveRange( width, width );
                }
            }

            curve.Times = times.ToArray();
            curve.Values = values.ToArray();
        }
    }
}
