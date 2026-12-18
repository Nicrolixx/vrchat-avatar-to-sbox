using System.Net;
using System.Net.Sockets;
using Boxchat.FaceBridge;

// BoxchatVR Face Bridge: VRCFaceTracking, Steam Link and the other face tracking programs send their values in OSC
// over UDP, as to VRChat, and an s&box game can't open a UDP socket. This takes them and hands them to the game over a
// WebSocket on this machine.

var options = Options.Parse( args );
if ( options is null )
{
	Console.WriteLine( Options.Usage );
	return 2;
}

Console.Title = "BoxchatVR Face Bridge";
Console.WriteLine( "BoxchatVR Face Bridge: eye and face tracking for BoxchatVR, from VRCFaceTracking, Steam Link or VRChat's OSC." );
Console.WriteLine( "Leave this window open while you play. Close it, or press Ctrl+C, to stop." );
Console.WriteLine();

var values = new FaceValues();
var native = new NativeSources();
long vrcftAt = -1;

UdpClient osc;
try
{
	osc = new UdpClient( new IPEndPoint( IPAddress.Loopback, options.OscPort ) );
}
catch ( SocketException )
{
	Console.WriteLine( $"Port {options.OscPort} is taken: VRChat, or another OSC program, is running. Close it and start the bridge again." );
	return 1;
}

// Steam Link's "Custom" OSC port. Taken when VRCFaceTracking reads Steam Link itself (its LinkFT module): fine then
UdpClient? steamLink = null;
if ( options.SteamLinkPort != options.OscPort )
{
	try
	{
		steamLink = new UdpClient( new IPEndPoint( IPAddress.Loopback, options.SteamLinkPort ) );
	}
	catch ( SocketException )
	{
		Console.WriteLine( $"Port {options.SteamLinkPort} is taken (VRCFaceTracking's Steam Link module?): Steam Link is read on {options.OscPort} only." );
	}
}

var game = new GameLink( values );
if ( !game.Start( options.GamePorts ) )
{
	Console.WriteLine( $"Ports {string.Join( " and ", options.GamePorts )} are all taken on this machine: the game can't reach the bridge." );
	return 1;
}

Console.WriteLine( $"Listening on UDP {options.OscPort}{(steamLink is null ? "" : $" and {options.SteamLinkPort} (Steam Link)")}, the game connects to ws://localhost:{game.Port}{GameLink.Path}." );

using var stop = new CancellationTokenSource();
Console.CancelKeyPress += ( _, e ) =>
{
	e.Cancel = true;
	stop.Cancel();
};

var listening = new List<Task> { ListenAsync( osc ), AskEverythingAsync(), game.RunAsync( stop.Token ), ReportAsync(), UpdateNativeAsync() };
if ( steamLink is not null ) listening.Add( ListenAsync( steamLink ) );
await Task.WhenAll( listening );
osc.Dispose();
steamLink?.Dispose();
return 0;

async Task ListenAsync( UdpClient socket )
{
	var messages = new List<OscMessage>();
	while ( !stop.IsCancellationRequested )
	{
		UdpReceiveResult packet;
		try
		{
			packet = await socket.ReceiveAsync( stop.Token );
		}
		catch ( OperationCanceledException )
		{
			return;
		}
		catch ( SocketException )
		{
			continue;
		}

		messages.Clear();
		Osc.Read( packet.Buffer, messages.Add );
		Take( messages, Environment.TickCount64 );
	}
}

void Take( List<OscMessage> messages, long now )
{
	var heard = false;
	lock ( native )
	{
		// VRCFaceTracking sends avatar parameters, and VRChat's eye messages besides: while it talks, it alone counts
		if ( messages.Any( x => x.Address.StartsWith( FaceValues.Prefix, StringComparison.Ordinal ) ) )
		{
			vrcftAt = now;
			native.Silence = now + 2000;
		}

		foreach ( var message in messages )
		{
			if ( message.Address.StartsWith( FaceValues.Prefix, StringComparison.Ordinal ) )
			{
				if ( message.Single is { } value ) values.Set( message.Address, value );
				heard = true;
			}
			else heard |= native.Take( message, now );
		}
	}

	if ( heard ) values.Received( now );
}

// The sources that are not VRCFaceTracking become parameters at most every 10 ms, and stop when they go quiet
async Task UpdateNativeAsync()
{
	while ( !stop.IsCancellationRequested )
	{
		lock ( native ) native.Update( Environment.TickCount64, values );

		try
		{
			await Task.Delay( 10, stop.Token );
		}
		catch ( OperationCanceledException )
		{
			return;
		}
	}
}

// VRCFaceTracking sends only what the avatar it read from VRChat has. With no VRChat, it reads nothing: this asks it to
// send everything, the endpoint it keeps for tools like this one. Asked again and again, in case it starts later
async Task AskEverythingAsync()
{
	using var sender = new UdpClient( AddressFamily.InterNetwork );
	var message = Osc.Message( "/vrcft/settings/forceRelevant", true );
	var target = new IPEndPoint( IPAddress.Loopback, options.VrcftPort );
	while ( !stop.IsCancellationRequested )
	{
		try
		{
			await sender.SendAsync( message, target, stop.Token );
		}
		catch ( SocketException )
		{
		}
		catch ( OperationCanceledException )
		{
			return;
		}

		try
		{
			await Task.Delay( 2000, stop.Token );
		}
		catch ( OperationCanceledException )
		{
			return;
		}
	}
}

// One line each time something changes, not a stream of numbers
async Task ReportAsync()
{
	var said = "";
	while ( !stop.IsCancellationRequested )
	{
		var now = Environment.TickCount64;
		var since = values.SinceReceived( now );
		string tracking;
		if ( since < 0 ) tracking = "Tracking: nothing received yet. Start VRCFaceTracking (OSC ports 9000 out, 9001 in), or Steam Link with OSC on.";
		else if ( since > 3000 ) tracking = "Tracking: silent. Is VRCFaceTracking, or Steam Link, still running?";
		else
		{
			NativeSources.Kind eyes, face;
			lock ( native ) (eyes, face) = (native.Eyes, native.Face);
			var from = vrcftAt >= 0 && now - vrcftAt < 2000 ? "VRCFaceTracking"
				: string.Join( ", ", new[] { eyes, face }.Where( x => x != NativeSources.Kind.None ).Distinct().Select( Name ) );
			tracking = from.Length == 0 ? "Tracking: receiving, but no eyes or face in it." : $"Tracking: receiving from {from}, {values.Count} values.";
		}

		var playing = game.Games switch
		{
			0 => "Game: not connected. Start BoxchatVR, face tracking on (it is by default).",
			1 => "Game: connected.",
			var n => $"Game: {n} connected.",
		};

		var state = $"{tracking}  {playing}";
		if ( state != said )
		{
			said = state;
			Console.WriteLine( $"[{DateTime.Now:HH:mm:ss}] {tracking}" );
			Console.WriteLine( $"[{DateTime.Now:HH:mm:ss}] {playing}" );
		}

		try
		{
			await Task.Delay( 1000, stop.Token );
		}
		catch ( OperationCanceledException )
		{
			return;
		}
	}
}

static string Name( NativeSources.Kind kind ) => kind switch
{
	NativeSources.Kind.SteamLink => "Steam Link",
	NativeSources.Kind.VrchatEyes => "VRChat eye tracking OSC",
	_ => "VRChat face tracking OSC",
};

sealed record Options( int OscPort, int VrcftPort, int SteamLinkPort, int[] GamePorts )
{
	public const string Usage = """
		BoxchatFaceBridge [--osc-port 9000] [--vrcft-port 9001] [--steamlink-port 9015] [--game-port 8443]

		  --osc-port    Where VRCFaceTracking, or another program made for VRChat, sends (VRChat's port). Default 9000.
		  --vrcft-port  Where VRCFaceTracking listens (its "OSC in" port). Default 9001.
		  --steamlink-port  Steam Link's "Custom" OSC output port. Default 9015.
		  --game-port   The port the game connects to: 8443 or 8080, the only ones s&box allows.
		                Default: 8443, or 8080 when 8443 is taken.
		""";

	public static Options? Parse( string[] args )
	{
		var options = new Options( 9000, 9001, 9015, GameLink.DefaultPorts );
		for ( var i = 0; i < args.Length; i++ )
		{
			if ( args[i] is "-h" or "--help" or "/?" ) return null;
			if ( i + 1 >= args.Length || !int.TryParse( args[i + 1], out var port ) || port is < 1 or > 65535 ) return null;

			options = args[i] switch
			{
				"--osc-port" => options with { OscPort = port },
				"--vrcft-port" => options with { VrcftPort = port },
				"--steamlink-port" => options with { SteamLinkPort = port },
				"--game-port" when GameLink.DefaultPorts.Contains( port ) => options with { GamePorts = new[] { port } },
				_ => null,
			};

			if ( options is null ) return null;
			i++;
		}

		return options;
	}
}
