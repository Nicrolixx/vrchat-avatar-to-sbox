using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;

namespace Boxchat.FaceBridge;

/// <summary>
/// The WebSocket the game connects to, on this machine only. s&amp;box lets a game reach this machine on ports 80, 443,
/// 8080 and 8443 alone, by the name "localhost", so the bridge takes the first of 8443 and 8080 that is free.
///
/// A web page could also open a WebSocket to localhost and read the face of whoever has the bridge running: browsers
/// always say which page asks (the Origin header) and the game does not, so a request that says it is turned away.
/// </summary>
public sealed class GameLink
{
	public const string Path = "/face";
	public const int Version = 1;
	public static readonly int[] DefaultPorts = { 8443, 8080 };

	/// <summary>How often what changed is sent: VRCFaceTracking itself sends about this often.</summary>
	const int SendMilliseconds = 11;
	const int StatusMilliseconds = 500;

	readonly FaceValues _values;
	readonly List<TcpListener> _listeners = new();
	int _games;

	public int Port { get; private set; }

	/// <summary>How many games are connected now.</summary>
	public int Games => Volatile.Read( ref _games );

	public GameLink( FaceValues values ) => _values = values;

	/// <summary>Listens on the first of these ports that is free. False when none is.</summary>
	public bool Start( IEnumerable<int> ports )
	{
		foreach ( var port in ports )
		{
			var ipv4 = new TcpListener( IPAddress.Loopback, port );
			try
			{
				ipv4.Start();
			}
			catch ( SocketException )
			{
				continue;
			}

			_listeners.Add( ipv4 );
			Port = port;

			// "localhost" may be tried as ::1 first. Not every machine has IPv6, the bridge works without it
			var ipv6 = new TcpListener( IPAddress.IPv6Loopback, port );
			try
			{
				ipv6.Start();
				_listeners.Add( ipv6 );
			}
			catch ( SocketException )
			{
			}

			return true;
		}

		return false;
	}

	public Task RunAsync( CancellationToken stop ) => Task.WhenAll( _listeners.Select( x => AcceptAsync( x, stop ) ) );

	async Task AcceptAsync( TcpListener listener, CancellationToken stop )
	{
		using var stopping = stop.Register( listener.Stop );
		while ( !stop.IsCancellationRequested )
		{
			TcpClient client;
			try
			{
				client = await listener.AcceptTcpClientAsync( stop );
			}
			catch ( Exception ) when ( stop.IsCancellationRequested )
			{
				return;
			}
			catch ( SocketException )
			{
				continue;
			}

			_ = ServeAsync( client, stop );
		}
	}

	async Task ServeAsync( TcpClient client, CancellationToken stop )
	{
		using var _ = client;
		client.NoDelay = true;
		var stream = client.GetStream();

		using var timeout = CancellationTokenSource.CreateLinkedTokenSource( stop );
		timeout.CancelAfter( TimeSpan.FromSeconds( 5 ) );

		string? request;
		try
		{
			request = await ReadRequestAsync( stream, timeout.Token );
		}
		catch ( Exception )
		{
			return;
		}

		var answer = Handshake( request );
		try
		{
			await stream.WriteAsync( Encoding.ASCII.GetBytes( answer.Response ), stop );
		}
		catch ( Exception )
		{
			return;
		}

		if ( !answer.Accepted ) return;

		Interlocked.Increment( ref _games );
		using var session = CancellationTokenSource.CreateLinkedTokenSource( stop );
		try
		{
			// Pongs and the data are written from two tasks, one frame at a time
			var gate = new SemaphoreSlim( 1, 1 );
			var reading = ReadFramesAsync( stream, gate, session.Token );
			var writing = WriteAsync( stream, gate, session.Token );
			await Task.WhenAny( reading, writing );
		}
		catch ( Exception )
		{
		}
		finally
		{
			session.Cancel();
			Interlocked.Decrement( ref _games );
		}
	}

	async Task WriteAsync( NetworkStream stream, SemaphoreSlim gate, CancellationToken stop )
	{
		await SendTextAsync( stream, gate, $"h\tboxchatvr-face\t{Version}\n", stop );

		long since = 0;
		var lastStatus = Environment.TickCount64 - StatusMilliseconds;
		while ( !stop.IsCancellationRequested )
		{
			var now = Environment.TickCount64;
			if ( _values.Changes( ref since ) is { } changes ) await SendTextAsync( stream, gate, changes, stop );

			if ( now - lastStatus >= StatusMilliseconds )
			{
				lastStatus = now;
				await SendTextAsync( stream, gate, $"s\t{_values.SinceReceived( now )}\t{_values.Count}\n", stop );
			}

			await Task.Delay( SendMilliseconds, stop );
		}
	}

	/// <summary>Reads what the game sends: nothing but pings and the close, which end the session.</summary>
	static async Task ReadFramesAsync( NetworkStream stream, SemaphoreSlim gate, CancellationToken stop )
	{
		var header = new byte[14];
		while ( !stop.IsCancellationRequested )
		{
			await stream.ReadExactlyAsync( header.AsMemory( 0, 2 ), stop );
			var opcode = header[0] & 0x0F;
			var masked = (header[1] & 0x80) != 0;
			long length = header[1] & 0x7F;

			if ( length == 126 )
			{
				await stream.ReadExactlyAsync( header.AsMemory( 2, 2 ), stop );
				length = BinaryPrimitives.ReadUInt16BigEndian( header.AsSpan( 2 ) );
			}
			else if ( length == 127 )
			{
				await stream.ReadExactlyAsync( header.AsMemory( 2, 8 ), stop );
				length = BinaryPrimitives.ReadInt64BigEndian( header.AsSpan( 2 ) );
			}

			// A client always masks, and the game never has much to say
			if ( !masked || length is < 0 or > 65536 ) return;

			var mask = new byte[4];
			await stream.ReadExactlyAsync( mask, stop );
			var payload = new byte[length];
			await stream.ReadExactlyAsync( payload, stop );
			for ( var i = 0; i < payload.Length; i++ ) payload[i] ^= mask[i % 4];

			switch ( opcode )
			{
				case 0x8:
					await SendFrameAsync( stream, gate, 0x8, payload.AsMemory( 0, Math.Min( payload.Length, 2 ) ), stop );
					return;
				case 0x9:
					await SendFrameAsync( stream, gate, 0xA, payload, stop );
					break;
			}
		}
	}

	static Task SendTextAsync( NetworkStream stream, SemaphoreSlim gate, string text, CancellationToken stop ) =>
		SendFrameAsync( stream, gate, 0x1, Encoding.UTF8.GetBytes( text ), stop );

	/// <summary>One unmasked frame, as a server sends them.</summary>
	static async Task SendFrameAsync( NetworkStream stream, SemaphoreSlim gate, int opcode, ReadOnlyMemory<byte> payload, CancellationToken stop )
	{
		var frame = Frame( opcode, payload.Span );
		await gate.WaitAsync( stop );
		try
		{
			await stream.WriteAsync( frame, stop );
		}
		finally
		{
			gate.Release();
		}
	}

	public static byte[] Frame( int opcode, ReadOnlySpan<byte> payload )
	{
		var headerLength = payload.Length < 126 ? 2 : payload.Length <= ushort.MaxValue ? 4 : 10;
		var frame = new byte[headerLength + payload.Length];
		frame[0] = (byte)(0x80 | opcode);

		if ( headerLength == 2 ) frame[1] = (byte)payload.Length;
		else if ( headerLength == 4 )
		{
			frame[1] = 126;
			BinaryPrimitives.WriteUInt16BigEndian( frame.AsSpan( 2 ), (ushort)payload.Length );
		}
		else
		{
			frame[1] = 127;
			BinaryPrimitives.WriteInt64BigEndian( frame.AsSpan( 2 ), payload.Length );
		}

		payload.CopyTo( frame.AsSpan( headerLength ) );
		return frame;
	}

	static async Task<string?> ReadRequestAsync( NetworkStream stream, CancellationToken stop )
	{
		var buffer = new byte[8192];
		var length = 0;
		while ( length < buffer.Length )
		{
			var read = await stream.ReadAsync( buffer.AsMemory( length ), stop );
			if ( read == 0 ) return null;

			length += read;
			var end = buffer.AsSpan( 0, length ).IndexOf( "\r\n\r\n"u8 );
			if ( end >= 0 ) return Encoding.ASCII.GetString( buffer, 0, end );
		}

		return null;
	}

	public readonly record struct Answer( bool Accepted, string Response );

	/// <summary>What to answer an HTTP request: the switch to a WebSocket, or a refusal.</summary>
	public static Answer Handshake( string? request )
	{
		static Answer Refuse( int code, string reason ) =>
			new( false, $"HTTP/1.1 {code} {reason}\r\nContent-Length: 0\r\nConnection: close\r\n\r\n" );

		if ( string.IsNullOrEmpty( request ) ) return Refuse( 400, "Bad Request" );

		var lines = request.Split( "\r\n" );
		var start = lines[0].Split( ' ' );
		if ( start.Length != 3 || start[0] != "GET" ) return Refuse( 400, "Bad Request" );
		if ( start[1].Split( '?' )[0] != Path ) return Refuse( 404, "Not Found" );

		var headers = new Dictionary<string, string>( StringComparer.OrdinalIgnoreCase );
		foreach ( var line in lines.Skip( 1 ) )
		{
			var colon = line.IndexOf( ':' );
			if ( colon > 0 ) headers[line[..colon].Trim()] = line[(colon + 1)..].Trim();
		}

		if ( headers.ContainsKey( "Origin" ) ) return Refuse( 403, "Forbidden" );
		if ( !headers.TryGetValue( "Upgrade", out var upgrade ) || !upgrade.Equals( "websocket", StringComparison.OrdinalIgnoreCase ) ) return Refuse( 426, "Upgrade Required" );
		if ( !headers.TryGetValue( "Sec-WebSocket-Key", out var key ) || key.Length == 0 ) return Refuse( 400, "Bad Request" );

		return new Answer( true,
			"HTTP/1.1 101 Switching Protocols\r\n" +
			"Upgrade: websocket\r\n" +
			"Connection: Upgrade\r\n" +
			$"Sec-WebSocket-Accept: {AcceptKey( key )}\r\n\r\n" );
	}

	public static string AcceptKey( string key ) =>
		Convert.ToBase64String( SHA1.HashData( Encoding.ASCII.GetBytes( key + "258EAFA5-E914-47DA-95CA-C5AB0DC85B11" ) ) );
}
