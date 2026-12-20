// The engine's few types of maths the avatar's code counts with, with the same axes and the same order of operations.

public struct Vector2
{
	public float x;
	public float y;

	public Vector2( float x, float y )
	{
		this.x = x;
		this.y = y;
	}

	public static readonly Vector2 Zero = default;
	public readonly float Length => MathF.Sqrt( x * x + y * y );
	public static Vector2 operator +( Vector2 a, Vector2 b ) => new( a.x + b.x, a.y + b.y );
	public static Vector2 operator -( Vector2 a, Vector2 b ) => new( a.x - b.x, a.y - b.y );
	public static Vector2 operator *( Vector2 a, float b ) => new( a.x * b, a.y * b );
}

public struct Vector3 : IEquatable<Vector3>
{
	public float x;
	public float y;
	public float z;

	public Vector3( float x, float y, float z )
	{
		this.x = x;
		this.y = y;
		this.z = z;
	}

	public static readonly Vector3 Zero = default;
	public static readonly Vector3 One = new( 1f, 1f, 1f );
	public static readonly Vector3 Forward = new( 1f, 0f, 0f );
	public static readonly Vector3 Up = new( 0f, 0f, 1f );
	public static readonly Vector3 Down = new( 0f, 0f, -1f );

	public readonly float LengthSquared => x * x + y * y + z * z;
	public readonly float Length => MathF.Sqrt( LengthSquared );
	public readonly Vector3 Normal => LengthSquared > 0f ? this / Length : this;

	public static float Dot( Vector3 a, Vector3 b ) => a.x * b.x + a.y * b.y + a.z * b.z;
	public static Vector3 Cross( Vector3 a, Vector3 b ) => new( a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x );
	public readonly float Distance( Vector3 other ) => (this - other).Length;
	public readonly Vector3 WithZ( float value ) => new( x, y, value );

	public static Vector3 operator +( Vector3 a, Vector3 b ) => new( a.x + b.x, a.y + b.y, a.z + b.z );
	public static Vector3 operator -( Vector3 a, Vector3 b ) => new( a.x - b.x, a.y - b.y, a.z - b.z );
	public static Vector3 operator -( Vector3 a ) => new( -a.x, -a.y, -a.z );
	public static Vector3 operator *( Vector3 a, float b ) => new( a.x * b, a.y * b, a.z * b );
	public static Vector3 operator *( float b, Vector3 a ) => a * b;
	public static Vector3 operator /( Vector3 a, float b ) => new( a.x / b, a.y / b, a.z / b );
	public static bool operator ==( Vector3 a, Vector3 b ) => a.Equals( b );
	public static bool operator !=( Vector3 a, Vector3 b ) => !a.Equals( b );
	public static implicit operator Vector3( float all ) => new( all, all, all );

	public readonly bool Equals( Vector3 other ) => x == other.x && y == other.y && z == other.z;
	public override readonly bool Equals( object other ) => other is Vector3 v && Equals( v );
	public override readonly int GetHashCode() => HashCode.Combine( x, y, z );
}

public struct Vector4 : IEquatable<Vector4>
{
	public float x;
	public float y;
	public float z;
	public float w;

	public Vector4( float x, float y, float z, float w )
	{
		this.x = x;
		this.y = y;
		this.z = z;
		this.w = w;
	}

	public static bool operator ==( Vector4 a, Vector4 b ) => a.Equals( b );
	public static bool operator !=( Vector4 a, Vector4 b ) => !a.Equals( b );
	public readonly bool Equals( Vector4 other ) => x == other.x && y == other.y && z == other.z && w == other.w;
	public override readonly bool Equals( object other ) => other is Vector4 v && Equals( v );
	public override readonly int GetHashCode() => HashCode.Combine( x, y, z, w );
}

/// <summary>A turn. <c>a * b</c> is b, then a.</summary>
public struct Rotation
{
	public float x;
	public float y;
	public float z;
	public float w;

	public Rotation( float x, float y, float z, float w )
	{
		this.x = x;
		this.y = y;
		this.z = z;
		this.w = w;
	}

	public static readonly Rotation Identity = new( 0f, 0f, 0f, 1f );

	public readonly Rotation Normal
	{
		get
		{
			var length = MathF.Sqrt( x * x + y * y + z * z + w * w );
			return length > 0f ? new Rotation( x / length, y / length, z / length, w / length ) : Identity;
		}
	}

	public readonly Rotation Inverse
	{
		get
		{
			var length = x * x + y * y + z * z + w * w;
			return length > 0f ? new Rotation( -x / length, -y / length, -z / length, w / length ) : Identity;
		}
	}

	public static Rotation operator *( Rotation a, Rotation b ) => new(
		a.w * b.x + a.x * b.w + a.y * b.z - a.z * b.y,
		a.w * b.y - a.x * b.z + a.y * b.w + a.z * b.x,
		a.w * b.z + a.x * b.y - a.y * b.x + a.z * b.w,
		a.w * b.w - a.x * b.x - a.y * b.y - a.z * b.z );

	public static Vector3 operator *( Rotation q, Vector3 v )
	{
		var axis = new Vector3( q.x, q.y, q.z );
		var twice = Vector3.Cross( axis, v ) * 2f;
		return v + twice * q.w + Vector3.Cross( axis, twice );
	}

	/// <summary>Forward, the x axis, the way given, and up as near as it goes to the other.</summary>
	public static Rotation LookAt( Vector3 forward, Vector3 up )
	{
		var f = forward.Normal;
		var l = Vector3.Cross( up, f ).Normal;
		var u = Vector3.Cross( f, l );

		// The matrix whose columns are the three axes, as a turn
		var trace = f.x + l.y + u.z;
		if ( trace > 0f )
		{
			var s = MathF.Sqrt( trace + 1f ) * 2f;
			return new Rotation( (l.z - u.y) / s, (u.x - f.z) / s, (f.y - l.x) / s, s * 0.25f ).Normal;
		}

		if ( f.x > l.y && f.x > u.z )
		{
			var s = MathF.Sqrt( 1f + f.x - l.y - u.z ) * 2f;
			return new Rotation( s * 0.25f, (l.x + f.y) / s, (u.x + f.z) / s, (l.z - u.y) / s ).Normal;
		}

		if ( l.y > u.z )
		{
			var s = MathF.Sqrt( 1f + l.y - f.x - u.z ) * 2f;
			return new Rotation( (l.x + f.y) / s, s * 0.25f, (u.y + l.z) / s, (u.x - f.z) / s ).Normal;
		}

		{
			var s = MathF.Sqrt( 1f + u.z - f.x - l.y ) * 2f;
			return new Rotation( (u.x + f.z) / s, (u.y + l.z) / s, s * 0.25f, (f.y - l.x) / s ).Normal;
		}
	}
}

public struct Transform
{
	public Vector3 Position;
	public Rotation Rotation;
	public Vector3 Scale;

	public Transform( Vector3 position ) : this( position, Rotation.Identity )
	{
	}

	public Transform( Vector3 position, Rotation rotation, float scale = 1f )
	{
		Position = position;
		Rotation = rotation;
		Scale = scale;
	}

	public readonly Transform WithScale( float scale ) => new( Position, Rotation, scale );

	/// <summary>Another, which is in the same space as this one, as seen from this one. Both at scale 1 here.</summary>
	public readonly Transform ToLocal( Transform other )
	{
		var back = Rotation.Inverse;
		return new Transform( back * (other.Position - Position), back * other.Rotation );
	}
}

public struct BBox
{
	public Vector3 Mins;
	public Vector3 Maxs;

	public BBox( Vector3 mins, Vector3 maxs )
	{
		Mins = mins;
		Maxs = maxs;
	}

	public readonly BBox AddPoint( Vector3 p ) => new(
		new Vector3( MathF.Min( Mins.x, p.x ), MathF.Min( Mins.y, p.y ), MathF.Min( Mins.z, p.z ) ),
		new Vector3( MathF.Max( Maxs.x, p.x ), MathF.Max( Maxs.y, p.y ), MathF.Max( Maxs.z, p.z ) ) );
}

public struct Color32 : IEquatable<Color32>
{
	public byte r;
	public byte g;
	public byte b;
	public byte a;

	public Color32( byte r, byte g, byte b, byte a = 255 )
	{
		this.r = r;
		this.g = g;
		this.b = b;
		this.a = a;
	}

	public readonly bool Equals( Color32 other ) => r == other.r && g == other.g && b == other.b && a == other.a;
	public override readonly bool Equals( object other ) => other is Color32 c && Equals( c );
	public override readonly int GetHashCode() => r | g << 8 | b << 16 | a << 24;
}

public static class MathX
{
	public static float Clamp( this float v, float min, float max ) => v < min ? min : v > max ? max : v;
	public static int Clamp( this int v, int min, int max ) => v < min ? min : v > max ? max : v;
	public static float Approach( this float v, float to, float step ) => v > to ? MathF.Max( v - step, to ) : MathF.Min( v + step, to );
	public static float Lerp( float from, float to, float part ) => from + (to - from) * part;
}
