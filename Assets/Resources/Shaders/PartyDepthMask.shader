// Writes depth only. Drawn after the opaque world and before the river water, just above the water surface inside
// the secret-party cellars, so the Spree's big water plane does not show through the cellar floor while it is dry.
Shader "Stralau/PartyDepthMask"
{
    SubShader
    {
        Tags { "Queue" = "Transparent-1" "RenderType" = "Opaque" "IgnoreProjector" = "True" }
        Pass
        {
            ColorMask 0
            ZWrite On
            ZTest LEqual
            Cull Back
        }
    }
}
