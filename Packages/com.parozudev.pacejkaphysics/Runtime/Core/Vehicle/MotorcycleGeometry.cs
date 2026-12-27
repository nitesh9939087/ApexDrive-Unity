// ============================================================================
//  MotorcycleGeometry.cs
//  Geometría básica de la moto y reparto de cargas.
//
//  Fuentes:
//    - Cossalter §1.2–1.3 (Fig. 1-3, 1-4): distancia entre ejes p, lanzamiento ε,
//      avance a, desplazamiento de la horquilla d, avance normal an.
//      Rangos típicos: ε = 21–24° (deportivas), 27–34° (turismo);
//      a = 75–90 mm (competición), 90–100 mm (deportivas).
//    - Cossalter §3 (pág. 110): cargas estáticas y transferencia de carga
//      Nf = m·g·b/p − S·h/p ,  Nr = m·g·(p − b)/p + S·h/p
//      (b = distancia horizontal del eje trasero... medida desde el contacto
//       trasero al centro de masas; S = fuerza de tracción, negativa al frenar).
//    - Pacejka 11.20–11.24: lo mismo, con aerodinámica e inclinación.
//
//    - Cossalter cap. 5, Ejemplo 10: rigidez equivalente suspensión + neumático
//      en serie, y frecuencias de bote y cabeceo de la masa suspendida.
//    - Cossalter §7.1.2 (Fig. 7-10 a 7-12): modelo de "wobble" de un grado de
//      libertad, con el chasis fijo y sin longitud de relajación:
//      I·δ'' + (c + K·an²/V)·δ' + K·an·cos ε·δ = 0
//
//  Para qué sirve:
//    En el juego estas cargas NO se imponen: salen solas del Rigidbody y de los
//    muelles de los neumáticos. Estas funciones sirven para comprobar (tests)
//    que la moto en Unity reparte el peso y transfiere carga como dice el libro,
//    y para colocar el centro de masas a partir del reparto de pesos.
// ============================================================================

using System;

namespace ParozuDev.PacejkaPhysics.Core
{
    /// <summary>Fórmulas de geometría y cargas de la moto (Cossalter cap. 1 y 3).</summary>
    public static class MotorcycleGeometry
    {
        /// <summary>
        /// Avance a = (Rf·sin ε − d) / cos ε [m] (Cossalter ec. 1.1).
        /// Positivo cuando el contacto delantero queda detrás del punto donde el eje de
        /// dirección corta el suelo (lo normal).
        /// </summary>
        /// <param name="frontRadius">Radio de la rueda delantera Rf [m].</param>
        /// <param name="casterRad">Ángulo de lanzamiento ε [rad].</param>
        /// <param name="forkOffset">Desplazamiento de la horquilla d [m].</param>
        public static float Trail(float frontRadius, float casterRad, float forkOffset)
        {
            return (frontRadius * MathF.Sin(casterRad) - forkOffset) / MathF.Cos(casterRad);
        }

        /// <summary>
        /// Desplazamiento de la horquilla necesario para un avance dado: d = Rf·sin ε − a·cos ε [m].
        /// </summary>
        public static float ForkOffset(float frontRadius, float casterRad, float trail)
        {
            return frontRadius * MathF.Sin(casterRad) - trail * MathF.Cos(casterRad);
        }

        /// <summary>
        /// Avance normal an = a·cos ε [m]: distancia perpendicular del contacto al eje de dirección.
        /// Es el "brazo" con el que la fuerza lateral delantera hace girar la dirección.
        /// </summary>
        public static float NormalTrail(float trail, float casterRad)
        {
            return trail * MathF.Cos(casterRad);
        }

        /// <summary>
        /// Cargas estáticas: Nf = m·g·b/p, Nr = m·g·(p − b)/p [N] (Cossalter §3; Pacejka 11.24).
        /// </summary>
        /// <param name="mass">Masa total [kg].</param>
        /// <param name="gravity">g [m/s²] (positivo).</param>
        /// <param name="b">Distancia horizontal del contacto TRASERO al centro de masas [m].</param>
        /// <param name="wheelbase">Distancia entre ejes p [m].</param>
        public static void StaticLoads(float mass, float gravity, float b, float wheelbase,
                                       out float front, out float rear)
        {
            float w = mass * gravity;
            front = w * b / wheelbase;
            rear = w - front;
        }

        /// <summary>
        /// Transferencia de carga longitudinal ΔN = F·h/p [N] (Cossalter §3; Pacejka 11.21 sin aerodinámica).
        /// Con F &lt; 0 (frenando) la carga pasa a la rueda delantera: Nf = Nf0 − ΔN.
        /// </summary>
        /// <param name="longitudinalForce">Fuerza longitudinal total en el suelo S [N] (+ tracción, − frenada).</param>
        /// <param name="cogHeight">Altura del centro de masas h [m].</param>
        /// <param name="wheelbase">Distancia entre ejes p [m].</param>
        public static float LoadTransfer(float longitudinalForce, float cogHeight, float wheelbase)
        {
            return longitudinalForce * cogHeight / wheelbase;
        }
            /// <summary>
        /// Frecuencia natural sin amortiguar del "wobble" [Hz] (Cossalter §7.1.2):
        /// ν0 = (1/2π)·√(K·an·cos ε / I).
        /// </summary>
        /// <param name="corneringStiffness">Rigidez de deriva del neumático delantero K [N/rad].</param>
        /// <param name="normalTrail">Avance normal an [m].</param>
        /// <param name="casterRad">Lanzamiento ε [rad].</param>
        /// <param name="steerInertia">Inercia del conjunto delantero respecto al eje de dirección I [kg·m²].</param>
        public static float WobbleNaturalFrequency(float corneringStiffness, float normalTrail, float casterRad,
                                                   float steerInertia)
        {
            float k = corneringStiffness * normalTrail * MathF.Cos(casterRad);
            return MathF.Sqrt(k / steerInertia) / (2f * MathF.PI);
        }

        /// <summary>
        /// Factor de amortiguamiento del "wobble" (Cossalter §7.1.2):
        /// ζ = (c·V + K·an²) / (2·V·√(I·K·an·cos ε)). Baja al subir la velocidad.
        /// </summary>
        /// <param name="damping">Amortiguador de dirección c [N·m·s/rad].</param>
        /// <param name="speed">Velocidad V [m/s] (&gt; 0).</param>
        public static float WobbleDampingRatio(float corneringStiffness, float normalTrail, float casterRad,
                                               float steerInertia, float damping, float speed)
        {
            float v = MathF.Max(speed, 0.01f);
            float k = corneringStiffness * normalTrail * MathF.Cos(casterRad);
            return (damping * v + corneringStiffness * normalTrail * normalTrail) / (2f * v * MathF.Sqrt(steerInertia * k));
        }

        /// <summary>
        /// Frecuencia amortiguada del "wobble" ν = ν0·√(1 − ζ²) [Hz]; 0 si ζ ≥ 1 (no oscila).
        /// </summary>
        public static float WobbleFrequency(float corneringStiffness, float normalTrail, float casterRad,
                                            float steerInertia, float damping, float speed)
        {
            float z = WobbleDampingRatio(corneringStiffness, normalTrail, casterRad, steerInertia, damping, speed);
            if (z >= 1f) return 0f;
            return WobbleNaturalFrequency(corneringStiffness, normalTrail, casterRad, steerInertia) * MathF.Sqrt(1f - z * z);
        }
            /// <summary>
        /// Rigidez de dos muelles en serie: K = k1·k2 / (k1 + k2) [N/m]
        /// (suspensión + neumático, Cossalter Ejemplo 10).
        /// </summary>
        public static float SeriesStiffness(float k1, float k2)
        {
            return k1 * k2 / (k1 + k2);
        }

        /// <summary>
        /// Frecuencia de bote SIN acoplar con el cabeceo, como la calcula Cossalter
        /// (Ejemplo 10): ν = (1/2π)·√((Kf + Kr)/m) [Hz].
        /// </summary>
        public static float BounceFrequencyUncoupled(float mass, float frontStiffness, float rearStiffness)
        {
            return MathF.Sqrt((frontStiffness + rearStiffness) / mass) / (2f * MathF.PI);
        }

        /// <summary>
        /// Frecuencia de cabeceo SIN acoplar (Cossalter Ejemplo 10):
        /// ν = (1/2π)·√((Kf·lf² + Kr·lr²)/I) [Hz].
        /// </summary>
        /// <param name="frontDistance">Distancia horizontal del centro de masas a la rueda delantera lf [m].</param>
        /// <param name="rearDistance">Distancia horizontal del centro de masas a la rueda trasera lr [m].</param>
        public static float PitchFrequencyUncoupled(float pitchInertia, float frontStiffness, float rearStiffness,
                                                    float frontDistance, float rearDistance)
        {
            float k = frontStiffness * frontDistance * frontDistance + rearStiffness * rearDistance * rearDistance;
            return MathF.Sqrt(k / pitchInertia) / (2f * MathF.PI);
        }

        /// <summary>
        /// Frecuencias de bote y cabeceo ACOPLADAS (sistema de 2 grados de libertad z, θ):
        /// K = [[Kf+Kr, Kf·lf − Kr·lr], [Kf·lf − Kr·lr, Kf·lf² + Kr·lr²]], M = diag(m, I).
        /// Cuando Kf·lf ≠ Kr·lr los dos movimientos se mezclan y las frecuencias se separan
        /// un poco de las sin acoplar. Devuelve la menor (≈ bote) y la mayor (≈ cabeceo) [Hz],
        /// y la forma de cada modo como θ/z [rad/m].
        /// </summary>
        public static void BouncePitchModes(float mass, float pitchInertia, float frontStiffness, float rearStiffness,
                                            float frontDistance, float rearDistance,
                                            out float lowHz, out float highHz,
                                            out float lowShape, out float highShape)
        {
            float k11 = frontStiffness + rearStiffness;
            float k12 = frontStiffness * frontDistance - rearStiffness * rearDistance;
            float k22 = frontStiffness * frontDistance * frontDistance + rearStiffness * rearDistance * rearDistance;

            // Autovalores de M⁻¹K: [[k11/m, k12/m], [k12/I, k22/I]]
            float a = k11 / mass, b = k12 / mass, c = k12 / pitchInertia, d = k22 / pitchInertia;
            float tr = a + d, det = a * d - b * c;
            float disc = MathF.Sqrt(MathF.Max(tr * tr * 0.25f - det, 0f));
            float l1 = tr * 0.5f - disc, l2 = tr * 0.5f + disc;
            lowHz = MathF.Sqrt(l1) / (2f * MathF.PI);
            highHz = MathF.Sqrt(l2) / (2f * MathF.PI);

            // Forma del modo: (a − λ)·z + b·θ = 0 → θ/z = (λ − a)/b
            float bb = MathF.Abs(b) > 1e-9f ? b : 1e-9f;
            lowShape = (l1 - a) / bb;
            highShape = (l2 - a) / bb;
        }
    }
}