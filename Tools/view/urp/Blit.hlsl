#ifndef VIEW_BLIT
#define VIEW_BLIT
struct Varyings { float4 positionCS : SV_POSITION; float2 texcoord : TEXCOORD0; };
Varyings Vert(uint id : SV_VertexID) { Varyings o; o.texcoord = float2((id << 1) & 2, id & 2); o.positionCS = float4(o.texcoord * 2.0 - 1.0, 0.0, 1.0); return o; }
#endif
