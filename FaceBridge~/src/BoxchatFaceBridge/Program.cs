using System.Net;
using System.Net.Sockets;
using Boxchat.FaceBridge;

// BoxchatVR Face Bridge: VRCFaceTracking sends its values in OSC over UDP, as to VRChat, and an s&box game can't open
// a UDP socket. This takes them and hands them to the game over a WebSocket on this machine.

var options = Options.Parse( args );
if ( options is null )
{
	Console.WriteLine( Options.Usage );
	return 2;
}

Console.Title = "BoxchatVR Face Bridge";
Console.WriteLine( "BoxchatVR Face Bridge: eye and face tracking from VRCFaceTracking for BoxchatVR." );
Console.WriteLine( "Leave this window open while you play. Close it, or press Ctrl+C, to stop." );
Console.WriteLine();

var values = new FaceValues();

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

var game = new GameLink( values );
if ( !game.Start( options.GamePorts ) )
{
	Console.WriteLine( $"Ports {string.Join( " and ", options.GamePorts )} are all taken on this machine: the game can't reach the bridge." );
	return 1;
}

Console.WriteLine( $"Listening to VRCFaceTracking on UDP {options.OscPort}, the game connects to ws://localhost:{game.Port}{GameLink.Path}." );

using var stop = new CancellationTokenSource();
Console.CancelKeyPress += ( _, e ) =>
{
	e.Cancel = true;
	stop.Cancel();
};

await Task.WhenAll( ListenAsync(), AskEverythingAsync(), game.RunAsync( stop.Token ), ReportAsync() );
osc.Dispose();
return 0;

async Task ListenAsync()
{
	while ( !stop.IsCancellationRequested )
	{
		UdpReceiveResult packet;
		try
		{
			packet = await osc.ReceiveAsync( stop.Token );
		}
		catch ( OperationCanceledException )
		{
			return;
		}
		catch ( SocketException )
		{
			continue;
		}

		values.Received( Environment.TickCount64 );
		Osc.Read( packet.Buffer, values.Set );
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
		var since = values.SinceReceived( Environment.TickCount64 );
		var tracking = since < 0 ? "VRCFaceTracking: nothing received yet. Start it, with its default OSC ports (9000 out, 9001 in)."
			: since > 3000 ? "VRCFaceTracking: silent. Is it still running?"
			: $"VRCFaceTracking: receiving, {values.Count} values.";
		var playing = game.Games switch
		{
			0 => "Game: not connected. Start BoxchatVR, face tracking on (it is by default).",
			1 => "Game: connected.",
			var n => $"Game: {n} connected.",
		};

		var now = $"{tracking}  {playing}";
		if ( now != said )
		{
			said = now;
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

sealed record Options( int OscPort, int VrcftPort, int[] GamePorts )
{
	public const string Usage = """
		BoxchatFaceBridge [--osc-port 9000] [--vrcft-port 9001] [--game-port 8443]

		  --osc-port    Where VRCFaceTracking sends (its "OSC out" port). Default 9000.
		  --vrcft-port  Where VRCFaceTracking listens (its "OSC in" port). Default 9001.
		  --game-port   The port the game connects to: 8443 or 8080, the only ones s&box allows.
		                Default: 8443, or 8080 when 8443 is taken.
		""";

	public static Options? Parse( string[] args )
	{
		var options = new Options( 9000, 9001, GameLink.DefaultPorts );
		for ( var i = 0; i < args.Length; i++ )
		{
			if ( args[i] is "-h" or "--help" or "/?" ) return null;
			if ( i + 1 >= args.Length || !int.TryParse( args[i + 1], out var port ) || port is < 1 or > 65535 ) return null;

			options = args[i] switch
			{
				"--osc-port" => options with { OscPort = port },
				"--vrcft-port" => options with { VrcftPort = port },
				"--game-port" when GameLink.DefaultPorts.Contains( port ) => options with { GamePorts = new[] { port } },
				_ => null,
			};

			if ( options is null ) return null;
			i++;
		}

		return options;
	}
}
