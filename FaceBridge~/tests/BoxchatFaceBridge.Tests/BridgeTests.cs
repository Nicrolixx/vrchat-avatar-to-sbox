using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Text;
using Boxchat.FaceBridge;
using Xunit;

public class OscTests
{
	static List<(string Address, OscValue Value)> ReadAll( byte[] packet )
	{
		var read = new List<(string, OscValue)>();
		Osc.Read( packet, ( address, value ) => read.Add( (address, value) ) );
		return read;
	}

	[Fact]
	public void ReadsAFloat()
	{
		var read = ReadAll( Osc.Message( "/avatar/parameters/v2/JawOpen", 0.25f ) );
		Assert.Equal( [("/avatar/parameters/v2/JawOpen", new OscValue( 0.25f, false ))], read );
	}

	[Fact]
	public void ReadsSwitches()
	{
		Assert.Equal( new OscValue( 1f, true ), ReadAll( Osc.Message( "/a", true ) )[0].Value );
		Assert.Equal( new OscValue( 0f, true ), ReadAll( Osc.Message( "/a", false ) )[0].Value );
	}

	[Fact]
	public void ReadsBundlesInsideBundles()
	{
		var inner = Osc.Bundle( Osc.Message( "/b", 0.5f ) );
		var read = ReadAll( Osc.Bundle( Osc.Message( "/a", true ), inner ) );
		Assert.Equal( ["/a", "/b"], read.Select( x => x.Address ) );
	}

	[Fact]
	public void SkipsWhatItCannotRead()
	{
		var message = Osc.Message( "/avatar/parameters/x", 1f );
		Assert.Empty( ReadAll( message[..^2] ) );
		Assert.Empty( ReadAll( "#bundle\0garbage!"u8.ToArray() ) );
		Assert.Empty( ReadAll( new byte[] { (byte)'/', 0, 0 } ) );

		var bundle = Osc.Bundle( message );
		bundle[19] = 200; // an element larger than the packet
		Assert.Empty( ReadAll( bundle ) );
	}
}

public class FaceValuesTests
{
	[Fact]
	public void KeepsTheFloatOfANameSentAsBoth()
	{
		var values = new FaceValues();
		values.Set( "/avatar/parameters/v2/JawOpen", new OscValue( 1f, true ) );
		values.Set( "/avatar/parameters/v2/JawOpen", new OscValue( 0.3f, false ) );
		values.Set( "/avatar/parameters/v2/JawOpen", new OscValue( 0f, true ) );
		values.Set( "/avatar/parameters/EyeTrackingActive", new OscValue( 1f, true ) );
		values.Set( "/tracking/eye/EyesClosedAmount", new OscValue( 1f, false ) );

		long since = 0;
		Assert.Equal( "v\nv2/JawOpen\t0.3\nEyeTrackingActive\t1\tb\n", values.Changes( ref since ) );
		Assert.Null( values.Changes( ref since ) );

		values.Set( "/avatar/parameters/v2/JawOpen", new OscValue( 0.5f, false ) );
		Assert.Equal( "v\nv2/JawOpen\t0.5\n", values.Changes( ref since ) );

		long fresh = 0;
		Assert.Equal( 2, values.Changes( ref fresh )!.Split( '\n', StringSplitOptions.RemoveEmptyEntries ).Length - 1 );
	}
}

public class GameLinkTests
{
	[Fact]
	public void AcceptsTheRfcExample()
	{
		Assert.Equal( "s3pPLMBiTxaQ9kYGzzhZRbK+xOo=", GameLink.AcceptKey( "dGhlIHNhbXBsZSBub25jZQ==" ) );
	}

	const string Request = "GET /face HTTP/1.1\r\nHost: localhost:8443\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Key: dGhlIHNhbXBsZSBub25jZQ==\r\nSec-WebSocket-Version: 13";

	[Fact]
	public void RefusesWebPages()
	{
		Assert.True( GameLink.Handshake( Request ).Accepted );
		Assert.False( GameLink.Handshake( Request + "\r\nOrigin: https://example.com" ).Accepted );
		Assert.False( GameLink.Handshake( Request.Replace( "/face", "/" ) ).Accepted );
		Assert.False( GameLink.Handshake( "POST /face HTTP/1.1" ).Accepted );
	}

	[Fact]
	public async Task SendsWhatVrcftSent()
	{
		var values = new FaceValues();
		values.Set( "/avatar/parameters/v2/EyeX", new OscValue( -0.5f, false ) );

		var port = FreePort();
		var link = new GameLink( values );
		Assert.True( link.Start( [port] ) );

		using var stop = new CancellationTokenSource( TimeSpan.FromSeconds( 20 ) );
		var running = link.RunAsync( stop.Token );

		using var socket = new ClientWebSocket();
		await socket.ConnectAsync( new Uri( $"ws://localhost:{port}/face" ), stop.Token );

		var received = new StringBuilder();
		var buffer = new byte[65536];
		while ( !received.ToString().Contains( "v2/EyeX\t-0.5" ) || !received.ToString().Contains( "s\t" ) )
		{
			var result = await socket.ReceiveAsync( buffer, stop.Token );
			received.Append( Encoding.UTF8.GetString( buffer, 0, result.Count ) );
		}

		Assert.StartsWith( "h\tboxchatvr-face\t1\n", received.ToString() );

		values.Set( "/avatar/parameters/v2/EyeX", new OscValue( 0.75f, false ) );
		received.Clear();
		while ( !received.ToString().Contains( "v2/EyeX\t0.75" ) )
		{
			var result = await socket.ReceiveAsync( buffer, stop.Token );
			received.Append( Encoding.UTF8.GetString( buffer, 0, result.Count ) );
		}

		Assert.Equal( 1, link.Games );
		await socket.CloseAsync( WebSocketCloseStatus.NormalClosure, "", stop.Token );

		stop.Cancel();
		await running;
	}

	static int FreePort()
	{
		var listener = new TcpListener( IPAddress.Loopback, 0 );
		listener.Start();
		var port = ((IPEndPoint)listener.LocalEndpoint).Port;
		listener.Stop();
		return port;
	}
}
