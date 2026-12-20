// What .NET has and Unity's does not.

using System.Buffers.Binary;

namespace System.Runtime.CompilerServices
{
	internal static class IsExternalInit;
}

namespace System
{
	/// <summary>A number in two bytes, rounded as the processor does. It goes where its bits go.</summary>
	internal readonly struct Half
	{
		readonly short _bits;

		Half( int bits ) => _bits = unchecked( (short)bits );

		public static implicit operator short( Half half ) => half._bits;

		public static explicit operator Half( float value )
		{
			var bits = BitConverter.SingleToInt32Bits( value );
			var sign = (bits >> 16) & 0x8000;
			var size = bits & 0x7fffffff;

			if ( size > 0x7f800000 ) return new Half( sign | 0x7e00 );
			if ( size >= 0x477ff000 ) return new Half( sign | 0x7c00 );
			if ( size < 0x33000001 ) return new Half( sign );

			int kept, left, middle;
			if ( size < 0x38800000 )
			{
				// Too small for its own exponent
				var shift = 126 - (size >> 23);
				var whole = (size & 0x7fffff) | 0x800000;
				kept = whole >> shift;
				left = whole & ((1 << shift) - 1);
				middle = 1 << (shift - 1);
			}
			else
			{
				kept = (size - 0x38000000) >> 13;
				left = size & 0x1fff;
				middle = 0x1000;
			}

			if ( left > middle || (left == middle && (kept & 1) != 0) ) kept++;
			return new Half( sign | kept );
		}
	}

	internal static class LaterMethods
	{
		extension( MathF )
		{
			public static float CopySign( float size, float sign ) => MathF.Abs( size ) * (sign < 0f ? -1f : 1f);
		}

		extension( BinaryPrimitives )
		{
			public static float ReadSingleLittleEndian( ReadOnlySpan<byte> bytes ) => BitConverter.Int32BitsToSingle( BinaryPrimitives.ReadInt32LittleEndian( bytes ) );
		}
	}
}
