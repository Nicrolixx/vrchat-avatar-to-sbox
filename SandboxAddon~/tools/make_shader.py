import sys
src,dst=sys.argv[1:3]
s=open(src,encoding='utf8',newline='').read().replace('\r\n','\n')
def r(a,b):
    global s
    assert s.count(a)==1,(s.count(a),a); s=s.replace(a,b)
r('''	public float3 BindPosition : TEXCOORD4;
}''','''	public float3 BindPosition : TEXCOORD4;
	// The vertex's row among those its part's morphs move, from 1, and the part
	public float2 Morph : TEXCOORD2;
}''')
r('''	public void Vertex( inout WorldVertexInput v, inout Varyings values )
	{
''','''	// Morphs a script can give: the avatar's file has them as a texture, and the script says which ones are on
	[Group( "Morphs" )] int MorphCount;
	[Group( "Morphs" )] float4 MorphSlots0;
	[Group( "Morphs" )] float4 MorphSlots1;
	[Group( "Morphs" )] float4 MorphSlots2;
	[Group( "Morphs" )] float4 MorphSlots3;
	[Group( "Morphs" )] float4 MorphWeights0;
	[Group( "Morphs" )] float4 MorphWeights1;
	[Group( "Morphs" )] float4 MorphWeights2;
	[Group( "Morphs" )] float4 MorphWeights3;
	[Input( Inputs.MorphAtlas, "Morphs", 10, 10 ), InputSpace( Inputs.MorphAtlas, ColorSpace.Linear ), InputDefault( Inputs.MorphAtlas, 0.0, 0.0, 0.0, 0.0 ), Pack( TextureFormat.RGBA16161616F ), Channel( Mask.RGBA, Inputs.MorphAtlas )] Texture2D MorphAtlas;

	float4 MorphTexel( int at ) { return MorphAtlas.Load( int3( at & 2047, at >> 11, 0 ) ); }

	float3 MorphMove( float2 place )
	{
		float4 slots[4] = { MorphSlots0, MorphSlots1, MorphSlots2, MorphSlots3 };
		float4 weights[4] = { MorphWeights0, MorphWeights1, MorphWeights2, MorphWeights3 };
		int row = int( place.x + 0.5 );
		int part = int( place.y + 0.5 );
		float3 move = 0.0;
		for ( int i = 0; i < 16; i++ )
		{
			float weight = weights[i >> 2][i & 3];
			if ( weight == 0.0 ) continue;

			// Where this morph's vertices of this part are: the numbers are in two halves
			int entry = ( part * MorphCount + int( slots[i >> 2][i & 3] + 0.5 ) ) * 2;
			float4 where = MorphTexel( entry );
			float2 count = MorphTexel( entry + 1 ).xy;
			int from = row - int( where.z * 2048.0 + where.w + 0.5 );
			if ( from < 0 || from >= int( count.x * 2048.0 + count.y + 0.5 ) ) continue;

			move += MorphTexel( int( where.x * 2048.0 + where.y + 0.5 ) + from ).xyz * weight;
		}
		return move;
	}

	public void Vertex( inout WorldVertexInput v, inout Varyings values )
	{
		if ( MorphCount > 0 && values.Morph.x > 0.5 )
		{
			float3 move = MorphMove( values.Morph );
			float3 normal = normalize( v.Normal );
			float3 tangent = normalize( v.TangentU );
			v.Position += tangent * move.x + cross( normal, tangent ) * move.y + normal * move.z;
		}

''')
open(dst,'w',encoding='utf8',newline='\n').write(s)
