using System.Collections;
using System.Globalization;
using System.Reflection;
using System.Text;

namespace Sandbox
{
	/// <summary>
	/// Reads the description of an avatar, as the engine's own reader does: names whatever their case, points and turns as
	/// "x,y,z" strings, and what is not known passed over.
	/// </summary>
	public static class Json
	{
		public static T Deserialize<T>( string text )
		{
			var at = 0;
			var read = Value( text, ref at, typeof( T ) );
			Space( text, ref at );
			if ( at != text.Length ) throw Damaged();
			return (T)read;
		}

		static Exception Damaged() => new FormatException( "The avatar's description is damaged." );

		static void Space( string s, ref int at )
		{
			while ( at < s.Length && s[at] is ' ' or '\t' or '\r' or '\n' ) at++;
		}

		static char Next( string s, ref int at )
		{
			Space( s, ref at );
			return at < s.Length ? s[at] : throw Damaged();
		}

		static void Take( string s, ref int at, char wanted )
		{
			if ( Next( s, ref at ) != wanted ) throw Damaged();
			at++;
		}

		/// <summary>A value as this type, or anything, thrown away, for no type.</summary>
		static object Value( string s, ref int at, Type type )
		{
			switch ( Next( s, ref at ) )
			{
				case '{': return Object( s, ref at, type );
				case '[': return List( s, ref at, type );
				case '"': return FromText( Text( s, ref at ), type );
			}

			var start = at;
			while ( at < s.Length && s[at] is not (',' or ']' or '}' or ' ' or '\t' or '\r' or '\n') ) at++;
			var word = s.Substring( start, at - start );
			if ( word == "null" ) return type is { IsValueType: true } && Nullable.GetUnderlyingType( type ) is null ? Activator.CreateInstance( type ) : null;
			if ( type is null ) return null;

			type = Nullable.GetUnderlyingType( type ) ?? type;
			if ( word is "true" or "false" ) return type == typeof( bool ) ? word == "true" : throw Damaged();

			var number = double.Parse( word, NumberStyles.Float, CultureInfo.InvariantCulture );
			if ( type.IsEnum ) return Enum.ToObject( type, (int)number );
			if ( type == typeof( float ) ) return float.Parse( word, NumberStyles.Float, CultureInfo.InvariantCulture );
			return Convert.ChangeType( number, type, CultureInfo.InvariantCulture );
		}

		static object FromText( string text, Type type )
		{
			if ( type is null ) return null;
			if ( type == typeof( string ) ) return text;
			if ( type.IsEnum ) return Enum.Parse( type, text, true );

			var n = text.Split( ',' ).Select( x => float.Parse( x, NumberStyles.Float, CultureInfo.InvariantCulture ) ).ToArray();
			if ( type == typeof( Vector3 ) && n.Length == 3 ) return new Vector3( n[0], n[1], n[2] );
			if ( type == typeof( Vector4 ) && n.Length == 4 ) return new Vector4( n[0], n[1], n[2], n[3] );
			if ( type == typeof( Rotation ) && n.Length == 4 ) return new Rotation( n[0], n[1], n[2], n[3] );
			throw Damaged();
		}

		static object List( string s, ref int at, Type type )
		{
			var of = type is null ? null : type.IsArray ? type.GetElementType() : type.IsGenericType ? type.GetGenericArguments()[0] : throw Damaged();
			var list = of is null ? null : (IList)Activator.CreateInstance( typeof( List<> ).MakeGenericType( of ) );

			Take( s, ref at, '[' );
			while ( Next( s, ref at ) != ']' )
			{
				var value = Value( s, ref at, of );
				list?.Add( value );
				if ( Next( s, ref at ) == ',' ) at++;
			}

			at++;
			if ( type is not { IsArray: true } ) return list;

			var array = Array.CreateInstance( of, list.Count );
			list.CopyTo( array, 0 );
			return array;
		}

		static object Object( string s, ref int at, Type type )
		{
			var made = type is null ? null : Activator.CreateInstance( type );
			var map = made as IDictionary;
			var of = map is null ? null : type.GetGenericArguments()[1];

			Take( s, ref at, '{' );
			while ( Next( s, ref at ) != '}' )
			{
				var key = Text( s, ref at );
				Take( s, ref at, ':' );
				if ( map is not null )
				{
					map[key] = Value( s, ref at, of );
				}
				else
				{
					var property = type?.GetProperty( key, BindingFlags.Instance | BindingFlags.Public | BindingFlags.IgnoreCase );
					var value = Value( s, ref at, property?.PropertyType );
					property?.SetValue( made, value );
				}

				if ( Next( s, ref at ) == ',' ) at++;
			}

			at++;
			return made;
		}

		static string Text( string s, ref int at )
		{
			Take( s, ref at, '"' );
			var text = new StringBuilder();
			while ( true )
			{
				if ( at >= s.Length ) throw Damaged();

				var c = s[at++];
				if ( c == '"' ) return text.ToString();
				if ( c != '\\' )
				{
					text.Append( c );
					continue;
				}

				if ( at >= s.Length ) throw Damaged();
				c = s[at++];
				if ( c == 'u' )
				{
					if ( at + 4 > s.Length ) throw Damaged();
					text.Append( (char)int.Parse( s.Substring( at, 4 ), NumberStyles.HexNumber, CultureInfo.InvariantCulture ) );
					at += 4;
				}
				else
				{
					text.Append( c switch { 'n' => '\n', 'r' => '\r', 't' => '\t', 'b' => '\b', 'f' => '\f', _ => c } );
				}
			}
		}
	}
}
