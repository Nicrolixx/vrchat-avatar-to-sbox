using Sandbox;
using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Collections.Generic;

/// <summary>What is known here of the avatar a player wears.</summary>
public sealed class VrcAvatarWearer
{
	public Guid Id;
	public string Hash = "";
	public string Name = "";
	public int Size;
	public long Flips;

	/// <summary>What was received of its file, up to <see cref="Have"/>.</summary>
	public byte[] File;
	public int Have;
	public int Acknowledged;
	public float Heard;
	public float Asked;

	public VrcAvatarModel Model;
	public VrcAvatarView View;
	public string Problem;
}

/// <summary>A copy of our avatar on its way to another player.</summary>
public sealed class VrcAvatarSending
{
	public Guid To;
	public int At;
	public int Received;
}

/// <summary>
/// The avatars of the players of this session. Each player's file is in their own game's data folder; the others get it
/// from them through the game's own messages, and only keep it in memory.
/// </summary>
public sealed class VrcAvatars : GameObjectSystem, IMenuBarEvent
{
	public const string Folder = "avatars";
	const string Extension = ".vrcsandbox";
	const string Settings = "avatars/settings.txt";

	const int PieceSize = 48 * 1024;

	/// <summary>How much of a file may be on its way to a player who did not say they got it yet.</summary>
	const int Window = 12 * PieceSize;

	/// <summary>What sending avatars may take of our connection, in bytes a second, for all the players together.</summary>
	const float SendRate = 3f * 1024f * 1024f;
	const int MaxSize = 40 * 1024 * 1024;

	/// <summary>What reading avatars may take of a frame, in milliseconds.</summary>
	const float ReadTime = 5f;

	readonly Dictionary<Guid, VrcAvatarWearer> _wearers = new Dictionary<Guid, VrcAvatarWearer>();
	readonly List<VrcAvatarSending> _sendings = new List<VrcAvatarSending>();

	/// <summary>The one of the scene that is played: messages are for it.</summary>
	static VrcAvatars Current() { return Game.ActiveScene.IsValid() ? Game.ActiveScene.GetSystem<VrcAvatars>() : null; }

	byte[] _own;
	string _ownFile = "";
	bool _showOthers = true;
	bool _started;
	float _allowance;
	float _checked;
	Sandbox.UI.Menu _menu;
	string _filled = "";

	public VrcAvatars( Scene scene ) : base( scene )
	{
		Listen( GameObjectSystem.Stage.StartUpdate, 0, Update, "VrcAvatars" );
	}

	static Guid Me() { return Connection.Local != null ? Connection.Local.Id : Guid.Empty; }

	public override void Dispose()
	{
		foreach ( var wearer in _wearers.Values )
		{
			if ( wearer.Model != null ) wearer.Model.Dispose();
		}

		_wearers.Clear();
		base.Dispose();
	}

	// ----------------------------------------------------------------------------------------------------------------
	// Our own avatar

	static List<string> Files()
	{
		if ( !FileSystem.Data.DirectoryExists( Folder ) ) return new List<string>();
		return FileSystem.Data.FindFile( Folder, "*" + Extension ).OrderBy( x => x ).ToList();
	}

	/// <summary>Wears a file of the avatars folder, or nothing.</summary>
	public void Wear( string file, long flips )
	{
		_sendings.Clear();
		_own = null;
		_ownFile = "";

		if ( !string.IsNullOrEmpty( file ) )
		{
			var path = Folder + "/" + file;
			if ( !FileSystem.Data.FileExists( path ) ) return;
			if ( FileSystem.Data.FileSize( path ) > MaxSize )
			{
				Log.Warning( "VRChat Avatars: " + file + " is too large to be sent to the other players." );
				return;
			}

			_own = FileSystem.Data.ReadAllBytes( path ).ToArray();
			_ownFile = file;
		}

		var wearer = new VrcAvatarWearer();
		wearer.Id = Me();
		wearer.Flips = flips;
		if ( _own != null )
		{
			wearer.Hash = Convert.ToHexString( SHA256.HashData( _own ) );
			wearer.Name = file.Replace( Extension, "" );
			wearer.Size = _own.Length;
			wearer.File = _own;
			wearer.Have = _own.Length;
		}

		Replace( wearer );
		Tell( wearer.Hash, wearer.Name, wearer.Size, wearer.Flips );
		Save();
	}

	void Save()
	{
		FileSystem.Data.CreateDirectory( Folder );
		var flips = _wearers.ContainsKey( Me() ) ? _wearers[Me()].Flips : 0;
		FileSystem.Data.WriteAllText( Settings, _ownFile + "\n" + flips + "\n" + (_showOthers ? "1" : "0") );
	}

	void Load()
	{
		FileSystem.Data.CreateDirectory( Folder );
		if ( !FileSystem.Data.FileExists( Settings ) ) return;

		var lines = FileSystem.Data.ReadAllText( Settings ).Split( '\n' );
		if ( lines.Length < 3 ) return;

		_showOthers = lines[2].Trim() != "0";
		long flips = 0;
		long.TryParse( lines[1].Trim(), out flips );
		var file = lines[0].Trim();
		if ( file.Length > 0 && Files().Contains( file ) ) Wear( file, flips );
	}

	// ----------------------------------------------------------------------------------------------------------------
	// The messages

	/// <summary>Someone's game is ready: the others say what they wear.</summary>
	[Rpc.Broadcast]
	static void Hello()
	{
		if ( Rpc.Caller == null || Rpc.Caller.Id == Me() || Current() == null ) return;
		Current().Greet( Rpc.Caller.Id );
	}

	void Greet( Guid to )
	{
		VrcAvatarWearer own;
		if ( !_wearers.TryGetValue( Me(), out own ) ) return;

		using ( Rpc.FilterInclude( x => x.Id == to ) )
		{
			Tell( own.Hash, own.Name, own.Size, own.Flips );
		}
	}

	[Rpc.Broadcast]
	static void Tell( string hash, string name, int size, long flips )
	{
		var caller = Rpc.Caller;
		if ( caller == null || caller.Id == Me() || Current() == null ) return;
		Current().Told( caller.Id, hash, name, size, flips );
	}

	void Told( Guid from, string hash, string name, int size, long flips )
	{
		if ( hash == null || name == null || hash.Length > 64 || name.Length > 100 ) return;

		VrcAvatarWearer known;
		if ( _wearers.TryGetValue( from, out known ) && known.Hash == hash )
		{
			known.Flips = flips;
			return;
		}

		var wearer = new VrcAvatarWearer();
		wearer.Id = from;
		wearer.Hash = hash;
		wearer.Name = name;
		wearer.Size = size;
		wearer.Flips = flips;
		if ( hash.Length > 0 && (size < 16 || size > MaxSize) ) wearer.Problem = "too large";
		Replace( wearer );
	}

	/// <summary>Says how much of the file we have, so that its wearer goes on sending.</summary>
	[Rpc.Broadcast]
	static void Ask( Guid to, string hash, int have, bool again )
	{
		if ( to != Me() || Rpc.Caller == null || Current() == null ) return;
		Current().Asked( Rpc.Caller.Id, hash, have, again );
	}

	void Asked( Guid from, string hash, int have, bool again )
	{
		VrcAvatarWearer own;
		if ( _own == null || !_wearers.TryGetValue( Me(), out own ) || own.Hash != hash || have < 0 || have > _own.Length ) return;

		var sending = _sendings.FirstOrDefault( x => x.To == from );
		if ( have == _own.Length )
		{
			if ( sending != null ) _sendings.Remove( sending );
			return;
		}

		if ( sending == null )
		{
			sending = new VrcAvatarSending();
			sending.To = from;
			sending.At = have;
			_sendings.Add( sending );
		}

		sending.Received = have;
		if ( again ) sending.At = have;
	}

	[Rpc.Broadcast]
	static void Give( string hash, int at, byte[] piece )
	{
		if ( Rpc.Caller == null || Rpc.Caller.Id == Me() || Current() == null ) return;
		Current().Given( Rpc.Caller.Id, hash, at, piece );
	}

	void Given( Guid from, string hash, int at, byte[] piece )
	{
		VrcAvatarWearer wearer;
		if ( !_wearers.TryGetValue( from, out wearer ) || wearer.Hash != hash || wearer.File == null || wearer.Have >= wearer.Size ) return;
		if ( piece == null || at != wearer.Have || piece.Length == 0 || piece.Length > PieceSize || at + piece.Length > wearer.Size ) return;

		Array.Copy( piece, 0, wearer.File, at, piece.Length );
		wearer.Have += piece.Length;
		wearer.Heard = RealTime.Now;

		if ( wearer.Have == wearer.Size )
		{
			Log.Info( "VRChat Avatars: received " + wearer.Name + ", " + wearer.Size / 1048576 + " MB in " + (int)(RealTime.Now - wearer.Asked) + " s" );
			SendAsk( wearer, false );
			if ( Convert.ToHexString( SHA256.HashData( wearer.File ) ) != wearer.Hash ) wearer.Problem = "damaged on its way";
		}
		else if ( wearer.Have - wearer.Acknowledged >= Window / 4 )
		{
			SendAsk( wearer, false );
		}
	}

	void SendAsk( VrcAvatarWearer wearer, bool again )
	{
		wearer.Acknowledged = wearer.Have;
		wearer.Heard = RealTime.Now;
		var to = wearer.Id;
		using ( Rpc.FilterInclude( x => x.Id == to ) )
		{
			Ask( to, wearer.Hash, wearer.Have, again );
		}
	}

	void Send()
	{
		_allowance = MathF.Min( _allowance + SendRate * RealTime.Delta, 4f * PieceSize );
		var waited = 0;
		while ( _own != null && _sendings.Count > 0 && waited < _sendings.Count && _allowance >= PieceSize )
		{
			// To each in its turn
			var sending = _sendings[0];
			_sendings.RemoveAt( 0 );
			_sendings.Add( sending );

			if ( sending.At >= _own.Length || sending.At - sending.Received >= Window )
			{
				waited++;
				continue;
			}

			waited = 0;
			var piece = new byte[Math.Min( PieceSize, _own.Length - sending.At )];
			Array.Copy( _own, sending.At, piece, 0, piece.Length );
			var to = sending.To;
			using ( Rpc.FilterInclude( x => x.Id == to ) )
			{
				Give( _wearers[Me()].Hash, sending.At, piece );
			}

			sending.At += piece.Length;
			_allowance -= piece.Length;
		}
	}

	// ----------------------------------------------------------------------------------------------------------------
	// Every frame

	void Update()
	{
		if ( Scene.IsEditor || Connection.Local == null || Game.ActiveScene != Scene ) return;


		if ( !_started )
		{
			_started = true;
			Hello();
			Load();
		}

		Send();

		if ( RealTime.Now - _checked > 0.5f )
		{
			_checked = RealTime.Now;
			Check();
			Refill();
		}

		// One avatar at a time is read, a little each frame
		foreach ( var wearer in _wearers.Values )
		{
			if ( wearer.Hash.Length == 0 || wearer.Problem != null || wearer.Have < wearer.Size || wearer.File == null ) continue;
			if ( wearer.Model == null )
			{
				if ( wearer.Id != Me() && !_showOthers ) continue;
				wearer.Model = new VrcAvatarModel( wearer.File );
			}

			if ( wearer.Model.IsReady ) continue;

			wearer.Model.Step( ReadTime );
			if ( wearer.Model.Problem != null )
			{
				wearer.Problem = wearer.Model.Problem;
				Log.Warning( "VRChat Avatars: " + wearer.Name + " cannot be worn. " + wearer.Problem );
			}

			break;
		}
	}

	void Check()
	{
		// Whoever left takes their avatar with them
		var here = Connection.All.Select( x => x.Id ).ToList();
		foreach ( var id in _wearers.Keys.ToList() )
		{
			if ( id == Me() || here.Contains( id ) ) continue;

			Replace( new VrcAvatarWearer { Id = id } );
			_wearers.Remove( id );
		}

		_sendings.RemoveAll( x => !here.Contains( x.To ) );

		var players = Scene.GetAllComponents<Player>().ToList();
		foreach ( var wearer in _wearers.Values )
		{
			if ( wearer.Hash.Length == 0 || wearer.Problem != null ) continue;

			var shown = wearer.Id == Me() || _showOthers;
			if ( shown && wearer.Have < wearer.Size )
			{
				// Its wearer has not said anything for a while, or was never asked
				if ( wearer.File == null )
				{
					wearer.File = new byte[wearer.Size];
					wearer.Asked = RealTime.Now;
					SendAsk( wearer, true );
				}
				else if ( RealTime.Now - wearer.Heard > 8f )
				{
					SendAsk( wearer, true );
				}
			}

			if ( !shown )
			{
				TakeOff( wearer );
				continue;
			}

			if ( wearer.Model == null || !wearer.Model.IsReady ) continue;

			if ( !wearer.View.IsValid() )
			{
				var player = players.FirstOrDefault( x => x.Network.OwnerId == wearer.Id || (wearer.Id == Me() && !x.IsProxy && x.Network.OwnerId == Guid.Empty) );
				if ( player == null || !player.Controller.IsValid() || !player.Controller.Renderer.IsValid() ) continue;

				var body = player.Controller.Renderer;
				var worn = new GameObject( body.GameObject, true, "VRChat avatar" );
				worn.Flags = GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked;
				wearer.View = worn.AddComponent<VrcAvatarView>();
				wearer.View.Wear( wearer.Model, body );
			}

			wearer.View.SetToggles( wearer.Flips );
		}
	}

	void TakeOff( VrcAvatarWearer wearer )
	{
		if ( wearer.View.IsValid() ) wearer.View.GameObject.Destroy();
		wearer.View = null;
	}

	void Replace( VrcAvatarWearer wearer )
	{
		VrcAvatarWearer before;
		if ( _wearers.TryGetValue( wearer.Id, out before ) )
		{
			TakeOff( before );
			if ( before.Model != null ) before.Model.Dispose();
		}

		_wearers[wearer.Id] = wearer;
	}

	// ----------------------------------------------------------------------------------------------------------------
	// The menu, in the bar along the top of the inspect menu

	void IMenuBarEvent.PopulateMenuBar( IMenuBarEvent.Event e )
	{
		// The bar is made once: what is in the menu is made again when there is something else to choose
		_menu = e.GetOrAddMenu( "VRChat Avatar", 150 );
		_filled = "";
		Refill();
	}

	void Refill()
	{
		if ( !_menu.IsValid() || _menu.IsOpen ) return;

		var choices = string.Join( "|", Files() ) + "|" + _ownFile + "|" + _showOthers;
		foreach ( var wearer in _wearers.Values ) choices += "|" + wearer.Id + wearer.Hash + wearer.Flips + wearer.Problem + (wearer.Model != null && wearer.Model.IsReady) + (wearer.Size > 0 ? 100L * wearer.Have / wearer.Size : 0L);
		if ( _filled == choices ) return;

		_filled = choices;
		Fill( _menu );
	}

	void Fill( Sandbox.UI.Menu menu )
	{
		menu.Clear();

		var files = Files();
		foreach ( var name in files )
		{
			var file = name;
			Func<bool> worn = () => _ownFile == file;
			Action<bool> wear = on => Wear( on ? file : "", 0 );
			var row = AddCheck( menu, file.Replace( Extension, "" ), worn, wear );
			row.StaysOpen = false;
		}

		if ( files.Count == 0 ) AddText( menu, "No avatar yet: export yours from Unity with the free tool linked on this addon's Workshop page, for \"Sandbox\"" );

		VrcAvatarWearer own;
		if ( _ownFile.Length > 0 && _wearers.TryGetValue( Me(), out own ) )
		{
			if ( own.Problem != null ) AddText( menu, own.Problem );
			else if ( own.Model != null && own.Model.IsReady && own.Model.Toggles.Count > 0 ) FillToggles( menu, own );
		}

		menu.AddSeparator();
		Func<bool> shown = () => _showOthers;
		Action<bool> show = on =>
		{
			_showOthers = on;
			Save();
		};
		AddCheck( menu, "Show other players' avatars", shown, show );

		foreach ( var wearer in _wearers.Values )
		{
			if ( wearer.Id == Me() || wearer.Hash.Length == 0 ) continue;

			var player = Connection.All.FirstOrDefault( x => x.Id == wearer.Id );
			var state = wearer.Problem != null ? wearer.Problem : wearer.Have < wearer.Size ? (int)(100f * wearer.Have / wearer.Size) + "%" : null;
			if ( state != null && player != null ) AddText( menu, player.DisplayName + ": " + state );
		}
	}

	/// <summary>The avatar's toggles, in the menus they came from: their parameters are named after those.</summary>
	void FillToggles( Sandbox.UI.Menu menu, VrcAvatarWearer own )
	{
		menu.AddSeparator();
		var toggles = own.Model.Toggles;
		var titles = new List<string>();
		for ( var t = 0; t < toggles.Count && t < 64; t++ )
		{
			var title = TitleOf( toggles[t] );
			if ( !titles.Contains( title ) ) titles.Add( title );
		}

		foreach ( var title in titles )
		{
			var section = menu.AddMenu( title );
			var rows = new List<Sandbox.UI.Menu>();
			var numbers = new List<int>();
			for ( var t = 0; t < toggles.Count && t < 64; t++ )
			{
				if ( TitleOf( toggles[t] ) != title ) continue;

				var number = t;
				numbers.Add( t );
				Func<bool> worn = () => IsOn( own, number );
				Action<bool> press = on =>
				{
					Press( own, number, on );

					// One may have turned another off
					for ( var r = 0; r < rows.Count; r++ ) rows[r].Checked = IsOn( own, numbers[r] );
				};
				rows.Add( AddCheck( section, toggles[t].Name, worn, press ) );
			}
		}
	}

	static string TitleOf( VrcAvatarToggle toggle )
	{
		var path = toggle.Parameter.Split( '/' );
		return path.Length > 2 ? path[path.Length - 2] : "Toggles";
	}

	static void AddText( Sandbox.UI.Menu menu, string text )
	{
		var row = menu.AddMenu( text );
		row.Enabled = false;
	}

	static Sandbox.UI.Menu AddCheck( Sandbox.UI.Menu menu, string text, Func<bool> get, Action<bool> set )
	{
		// Scripts do not find which AddOption a bare lambda is for
		Action<bool> toggled = value =>
		{
			if ( value != get() ) set( value );
		};
		var row = menu.AddOption( text, toggled );
		row.Checked = get();
		return row;
	}

	static bool IsOn( VrcAvatarWearer wearer, int number )
	{
		var toggles = wearer.Model.Toggles;
		if ( toggles[number].On )
		{
			// It was when the avatar was prepared: it is until one of the same choice is pressed
			for ( var t = 0; t < toggles.Count && t < 64; t++ )
			{
				if ( toggles[t].Parameter == toggles[number].Parameter && ((wearer.Flips >> t) & 1) != 0 ) return false;
			}

			return true;
		}

		return ((wearer.Flips >> number) & 1) != 0;
	}

	void Press( VrcAvatarWearer wearer, int number, bool on )
	{
		// Of those that set the same parameter, one is on at most
		var toggles = wearer.Model.Toggles;
		var first = -1;
		for ( var t = 0; t < toggles.Count && t < 64; t++ )
		{
			if ( toggles[t].Parameter != toggles[number].Parameter ) continue;

			wearer.Flips &= ~(1L << t);
			if ( toggles[t].On ) first = t;
		}

		if ( on && !toggles[number].On ) wearer.Flips |= 1L << number;
		if ( !on && first >= 0 ) wearer.Flips |= 1L << first;

		Tell( wearer.Hash, wearer.Name, wearer.Size, wearer.Flips );
		Save();
		if ( wearer.View.IsValid() ) wearer.View.SetToggles( wearer.Flips );
	}
}
