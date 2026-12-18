using System.Globalization;
using System.Text;

namespace Boxchat.FaceBridge;

/// <summary>
/// The latest value of every avatar parameter VRCFaceTracking sent, by name without "/avatar/parameters/". Each change
/// gets a number, so each game connected is sent what changed since it was last sent anything.
/// </summary>
public sealed class FaceValues
{
	public const string Prefix = "/avatar/parameters/";

	/// <summary>More names than VRCFaceTracking has ever sent; what comes after is ignored.</summary>
	const int MaxNames = 4096;

	sealed class Entry
	{
		public float Number;
		public bool IsSwitch;
		public long Change;
	}

	readonly object _lock = new();
	readonly Dictionary<string, Entry> _entries = new( StringComparer.Ordinal );
	long _change;
	long _lastReceived = -1;
	long _packets;

	/// <summary>How many names are known.</summary>
	public int Count
	{
		get { lock ( _lock ) return _entries.Count; }
	}

	public long Packets => Interlocked.Read( ref _packets );

	/// <summary>Milliseconds since the last packet from VRCFaceTracking, -1 when none came.</summary>
	public long SinceReceived( long now )
	{
		var last = Interlocked.Read( ref _lastReceived );
		return last < 0 ? -1 : Math.Max( 0, now - last );
	}

	public void Received( long now )
	{
		Interlocked.Exchange( ref _lastReceived, now );
		Interlocked.Increment( ref _packets );
	}

	/// <summary>
	/// Takes a value. VRCFaceTracking sends a bool and a float under the same name for most of its parameters (the bool
	/// is "below a half"): once a name had a float, its bools are not taken.
	/// </summary>
	public void Set( string address, OscValue value )
	{
		if ( !address.StartsWith( Prefix, StringComparison.Ordinal ) || address.Length == Prefix.Length || address.Length > 200 ) return;
		SetParameter( address[Prefix.Length..], value.Number, value.IsSwitch );
	}

	/// <summary>Takes a value by its parameter name, without "/avatar/parameters/".</summary>
	public void SetParameter( string name, float number, bool isSwitch )
	{
		var value = new OscValue( number, isSwitch );
		lock ( _lock )
		{
			if ( !_entries.TryGetValue( name, out var entry ) )
			{
				if ( _entries.Count >= MaxNames ) return;
				_entries[name] = entry = new Entry { Number = float.NaN };
			}
			else if ( value.IsSwitch && !entry.IsSwitch ) return;

			if ( entry.Number == value.Number && entry.IsSwitch == value.IsSwitch ) return;

			entry.Number = value.Number;
			entry.IsSwitch = value.IsSwitch;
			entry.Change = ++_change;
		}
	}

	/// <summary>
	/// What changed after change number <paramref name="since"/>, as lines "name TAB value", with " TAB b" after a
	/// switch; nothing when nothing did. <paramref name="since"/> becomes the last change written.
	/// </summary>
	public string? Changes( ref long since )
	{
		lock ( _lock )
		{
			if ( _change <= since ) return null;

			var text = new StringBuilder( "v\n" );
			foreach ( var (name, entry) in _entries )
			{
				if ( entry.Change <= since ) continue;

				text.Append( name ).Append( '\t' ).Append( entry.Number.ToString( "0.#####", CultureInfo.InvariantCulture ) );
				if ( entry.IsSwitch ) text.Append( "\tb" );
				text.Append( '\n' );
			}

			since = _change;
			return text.ToString();
		}
	}
}
