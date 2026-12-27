// ============================================================================
//  Aerodynamics.cs
//  Resistencia y sustentación del aire.
//
//  Fuentes:
//    - Cossalter §3.1 (Ejemplos 1, 2, 4 y 5): FD = ½·ρ·CD·A·V², FL = ½·ρ·CL·A·V²
//      (ρ = 1,167 kg/m³ en sus ejemplos). Deportiva: CD·A ≈ 0,30–0,35 m²,
//      CL·A ≈ 0,1 m² (hacia arriba: descarga las ruedas).
//    - Pacejka 11.17–11.21: Fd = CdA·u² (su CdA = ½ρ·CD·A = 0,2 kg/m), actuando
//      a una altura hd; transferencia de carga
//      ΔFz = (hd·Fd + h·Fax) / l,  con Fax = Fx,tot − Fd.
// ============================================================================

using System;

namespace ParozuDev.PacejkaPhysics.Core
{
    /// <summary>Fórmulas de aerodinámica de la moto.</summary>
    public static class Aerodynamics
    {
        /// <summary>Densidad del aire de los ejemplos de Cossalter [kg/m³].</summary>
        public const float CossalterAirDensity = 1.167f;

        /// <summary>Resistencia aerodinámica FD = ½·ρ·CD·A·V² [N].</summary>
        public static float Drag(float airDensity, float dragArea, float speed)
        {
            return 0.5f * airDensity * dragArea * speed * speed;
        }

        /// <summary>Sustentación FL = ½·ρ·CL·A·V² [N] (positiva hacia arriba).</summary>
        public static float Lift(float airDensity, float liftArea, float speed)
        {
            return 0.5f * airDensity * liftArea * speed * speed;
        }

        /// <summary>Velocidad a la que la resistencia vale una fuerza dada [m/s].</summary>
        public static float SpeedForDrag(float airDensity, float dragArea, float force)
        {
            return MathF.Sqrt(2f * MathF.Max(force, 0f) / (airDensity * dragArea));
        }

        /// <summary>
        /// Transferencia de carga de delante a detrás (Pacejka 11.21) [N]:
        /// ΔFz = (hd·Fd + h·Fax)/l. Positiva = carga que pasa a la rueda trasera.
        /// </summary>
        /// <param name="dragHeight">Altura del centro de presiones hd [m].</param>
        /// <param name="drag">Resistencia Fd [N].</param>
        /// <param name="cogHeight">Altura del centro de masas h [m].</param>
        /// <param name="accelerationForce">Fax = Fx,tot − Fd = m·ax [N].</param>
        /// <param name="wheelbase">Distancia entre ejes l [m].</param>
        public static float LoadTransfer(float dragHeight, float drag, float cogHeight, float accelerationForce,
                                         float wheelbase)
        {
            return (dragHeight * drag + cogHeight * accelerationForce) / wheelbase;
        }

        /// <summary>
        /// Velocidad a la que la rueda delantera se queda sin carga por el aire (Cossalter §3.3,
        /// Ejemplo 5), con el centro de presiones en el centro de masas y empuje = resistencia:
        /// (m·g − FL)·b/p − FD·h/p = 0 → V² = m·g·b / (½ρ·(CL·A·b + CD·A·h)) [m/s].
        /// b = distancia horizontal del contacto trasero al centro de masas.
        /// </summary>
        public static float FrontLiftOffSpeed(float mass, float gravity, float b, float cogHeight,
                                              float airDensity, float dragArea, float liftArea)
        {
            float k = 0.5f * airDensity * (liftArea * b + dragArea * cogHeight);
            return MathF.Sqrt(mass * gravity * b / k);
        }
    }
}