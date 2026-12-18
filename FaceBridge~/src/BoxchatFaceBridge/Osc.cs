using System.Buffers.Binary;
using System.Text;

namespace Boxchat.FaceBridge;

/// <summary>One value of an OSC message: a number, or a switch (OSC's T and F, or an int used as one).</summary>
public readonly record struct OscValue( float Number, bool IsSwitch );

/// <summary>
/// The little of OSC 1.0 that VRCFaceTracking sends: messages with one float, int or bool, alone or in bundles.
/// Anything else is skipped, never thrown on: the packets come from the network.
/// </summary>
public static class Osc
{
	const int MaxDepth = 8;

	/// <summary>Calls <paramref name="onValue"/> for each message of the packet that holds exactly one value.</summary>
	public static void Read( ReadOnlySpan<byte> packet, Action<string, OscValue> onValue ) => Read( packet, onValue, 0 );

	static void Read( ReadOnlySpan<byte> packet, Action<string, OscValue> onValue, int depth )
	{
		if ( depth > MaxDepth || packet.Length < 4 ) return;

		if ( packet[0] == (byte)'#' )
		{
			// "#bundle\0", a time tag, then elements each after their size
			if ( packet.Length < 16 || !packet[..8].SequenceEqual( "#bundle\0"u8 ) ) return;

			var at = 16;
			while ( at + 4 <= packet.Length )
			{
				var size = BinaryPrimitives.ReadInt32BigEndian( packet[at..] );
				at += 4;
				if ( size <= 0 || size % 4 != 0 || at + size > packet.Length ) return;

				Read( packet.Slice( at, size ), onValue, depth + 1 );
				at += size;
			}

			return;
		}

		if ( packet[0] != (byte)'/' ) return;

		var position = 0;
		if ( !ReadString( packet, ref position, out var address ) ) return;
		if ( !ReadString( packet, ref position, out var tags ) || tags.Length != 2 || tags[0] != ',' ) return;

		switch ( tags[1] )
		{
			case 'f' when position + 4 <= packet.Length:
				var number = BinaryPrimitives.ReadSingleBigEndian( packet[position..] );
				if ( float.IsFinite( number ) ) onValue( address, new OscValue( number, false ) );
				break;
			case 'i' when position + 4 <= packet.Length:
				onValue( address, new OscValue( BinaryPrimitives.ReadInt32BigEndian( packet[position..] ), false ) );
				break;
			case 'T':
				onValue( address, new OscValue( 1f, true ) );
				break;
			case 'F':
				onValue( address, new OscValue( 0f, true ) );
				break;
		}
	}

	/// <summary>An OSC string: ASCII, ended by a zero, padded to four bytes.</summary>
	static bool ReadString( ReadOnlySpan<byte> packet, ref int position, out string text )
	{
		text = "";
		var end = packet[position..].IndexOf( (byte)0 );
		if ( end < 0 ) return false;

		text = Encoding.ASCII.GetString( packet.Slice( position, end ) );
		position += (end + 4) & ~3;
		return position <= packet.Length;
	}

	/// <summary>A message holding one bool.</summary>
	public static byte[] Message( string address, bool value )
	{
		var bytes = new List<byte>();
		WriteString( bytes, address );
		WriteString( bytes, value ? ",T" : ",F" );
		return bytes.ToArray();
	}

	/// <summary>A message holding one float.</summary>
	public static byte[] Message( string address, float value )
	{
		var bytes = new List<byte>();
		WriteString( bytes, address );
		WriteString( bytes, ",f" );
		var number = new byte[4];
		BinaryPrimitives.WriteSingleBigEndian( number, value );
		bytes.AddRange( number );
		return bytes.ToArray();
	}

	/// <summary>Messages in a bundle to be read at once.</summary>
	public static byte[] Bundle( params byte[][] messages )
	{
		var bytes = new List<byte>( "#bundle\0"u8.ToArray() );
		bytes.AddRange( new byte[] { 0, 0, 0, 0, 0, 0, 0, 1 } );
		foreach ( var message in messages )
		{
			var size = new byte[4];
			BinaryPrimitives.WriteInt32BigEndian( size, message.Length );
			bytes.AddRange( size );
			bytes.AddRange( message );
		}

		return bytes.ToArray();
	}

	static void WriteString( List<byte> bytes, string text )
	{
		bytes.AddRange( Encoding.ASCII.GetBytes( text ) );
		bytes.Add( 0 );
		while ( bytes.Count % 4 != 0 ) bytes.Add( 0 );
	}
}
