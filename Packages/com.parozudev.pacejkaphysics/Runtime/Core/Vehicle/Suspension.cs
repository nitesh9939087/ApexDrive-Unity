// ============================================================================
//  Suspension.cs
//  Suspensión con masa no suspendida despreciable, en serie con el neumático.
//
//  Modelo (Cossalter cap. 5, Ejemplo 10):
//    chasis ── muelle k + amortiguador c (suspensión) ── centro de rueda ── muelle kt
//    + amortiguador ct (neumático) ── suelo
//  El centro de rueda no tiene masa: en cada paso la suspensión y el neumático
//  empujan lo mismo. Cossalter usa justo esta idea al hablar de "rigidez
//  equivalente": Keq = k·kt / (k + kt).
//
//  Variable: s = compresión a lo largo del recorrido de la rueda [m]
//  (0 = totalmente extendida, `travel` = a tope). Fuerza de la suspensión a lo
//  largo del recorrido:  Fs = k·s + F0 + c·ds/dt   (F0 = precarga).
//
//  Equilibrio del centro de rueda (sin masa), proyectando sobre la dirección
//  del recorrido u (hacia el chasis):
//      k·s + F0 + c·ṡ = Fz·a + Fxy
//  con Fz = kt·pen + ct·dpen/dt la fuerza normal del neumático, a = n·u, y
//  Fxy la parte de las fuerzas de frenada/tracción/lateral a lo largo de u
//  (frenando, la horquilla se hunde por esto). Al comprimir, la rueda sube:
//  pen baja en a·Δs.
//
//  Se resuelve con Euler implícito (estable aunque el paso sea grande frente a
//  c/(k + kt) ≈ 8 ms): ṡ sale de una ecuación lineal.
//
//  Por qué sin masa no suspendida: con 10–20 kg de rueda y el neumático de
//  150 kN/m, el "salto de rueda" está a ≈ 15–20 Hz y con 10 ms de paso la
//  integración explícita de Unity se volvería inestable. Para la dinámica de la
//  moto (bote, cabeceo, transferencia de carga, hundimiento al frenar) basta;
//  el salto de rueda se pierde.
// ============================================================================

using System;

namespace ParozuDev.PacejkaPhysics.Core
{
    /// <summary>Parámetros de una suspensión, medidos a lo largo del recorrido de la rueda.</summary>
    [Serializable]
    public struct SuspensionParams
    {
        /// <summary>Rigidez a lo largo del recorrido k [N/m].</summary>
        public float stiffness;
        /// <summary>Precarga F0: fuerza con la suspensión totalmente extendida [N].</summary>
        public float preload;
        /// <summary>Amortiguamiento al comprimir [N·s/m].</summary>
        public float bumpDamping;
        /// <summary>Amortiguamiento al extender [N·s/m].</summary>
        public float reboundDamping;
        /// <summary>Recorrido total [m].</summary>
        public float travel;
    }

    /// <summary>Estado de una suspensión.</summary>
    public struct SuspensionState
    {
        /// <summary>Compresión s [m] (0 = extendida).</summary>
        public float compression;
        /// <summary>Velocidad de compresión ds/dt [m/s] (+ = comprimiendo).</summary>
        public float velocity;
    }

    /// <summary>Resultado de un paso de suspensión.</summary>
    public struct SuspensionOutput
    {
        /// <summary>Fuerza normal del neumático Fz [N] (≥ 0).</summary>
        public float Fz;
        /// <summary>Penetración del neumático tras el paso [m].</summary>
        public float penetration;
        /// <summary>Fuerza de la suspensión a lo largo del recorrido [N].</summary>
        public float springForce;
        /// <summary>true si ha llegado al tope de compresión.</summary>
        public bool bottomedOut;
        /// <summary>true si está totalmente extendida.</summary>
        public bool toppedOut;
    }

    /// <summary>Paso de la suspensión sin masa en serie con el neumático.</summary>
    public static class Suspension
    {
        /// <summary>
        /// Avanza la suspensión un paso h.
        /// </summary>
        /// <param name="st">Estado (se actualiza).</param>
        /// <param name="p">Parámetros de la suspensión.</param>
        /// <param name="tire">Muelle y amortiguador radiales del neumático.</param>
        /// <param name="h">Paso de tiempo [s].</param>
        /// <param name="inContact">El neumático toca el suelo con la compresión actual.</param>
        /// <param name="penetration">Penetración con la compresión actual (antes del paso) [m].</param>
        /// <param name="penetrationRateBody">Velocidad de hundimiento debida solo al movimiento
        /// del chasis (sin la de la suspensión) [m/s].</param>
        /// <param name="a">Coseno entre la normal del suelo y la dirección del recorrido (≈ 1 detrás,
        /// ≈ cos ε delante).</param>
        /// <param name="otherForceAlongTravel">Fuerzas del neumático en el plano del suelo
        /// (Fx, Fy) proyectadas sobre el recorrido [N].</param>
        public static SuspensionOutput Step(ref SuspensionState st, in SuspensionParams p, in RadialParams tire,
                                            float h, bool inContact, float penetration, float penetrationRateBody,
                                            float a, float otherForceAlongTravel)
        {
            float s0 = st.compression;
            float k = p.stiffness;
            var o = new SuspensionOutput();

            if (inContact && a > 1e-3f)
            {
                // k(s0 + hṡ) + F0 + c·ṡ = [kt(pen − h·ṡ·a) + ct(prb − ṡ·a)]·a + Fxy
                float rhs = (tire.stiffness * penetration + tire.damping * penetrationRateBody) * a
                          + otherForceAlongTravel - k * s0 - p.preload;
                float baseCoef = k * h + tire.stiffness * h * a * a + tire.damping * a * a;

                // El amortiguador depende del sentido: primero se prueba comprimiendo.
                float sdot = rhs / (baseCoef + p.bumpDamping);
                if (sdot < 0f)
                    sdot = rhs / (baseCoef + p.reboundDamping);

                float s1 = s0 + h * sdot;
                if (s1 > p.travel) { s1 = p.travel; sdot = (s1 - s0) / h; o.bottomedOut = true; }
                if (s1 < 0f) { s1 = 0f; sdot = (s1 - s0) / h; o.toppedOut = true; }

                float pen = penetration - (s1 - s0) * a;
                float Fz = tire.stiffness * pen + tire.damping * (penetrationRateBody - sdot * a);

                if (pen > 0f && Fz > 0f)
                {
                    st.compression = s1;
                    st.velocity = sdot;
                    o.Fz = Fz;
                    o.penetration = pen;
                    o.springForce = k * s1 + p.preload + (sdot >= 0f ? p.bumpDamping : p.reboundDamping) * sdot;
                    return o;
                }
            }

            // En el aire (o el neumático ya no empuja): la suspensión se extiende sola.
            // k(s0 + hṡ) + F0 + c·ṡ = 0
            {
                float sdot = -(k * s0 + p.preload) / (k * h + p.reboundDamping);
                float s1 = s0 + h * sdot;
                if (s1 < 0f) { s1 = 0f; sdot = (s1 - s0) / h; o.toppedOut = true; }
                st.compression = s1;
                st.velocity = sdot;
                o.Fz = 0f;
                o.penetration = 0f;
                o.springForce = k * s1 + p.preload + p.reboundDamping * sdot;
                return o;
            }
        }

        /// <summary>
        /// Precarga para que, con la carga vertical dada en la rueda, la compresión estática
        /// sea <paramref name="staticCompression"/>: F0 = W·a − k·s0 (nunca negativa).
        /// </summary>
        public static float PreloadFor(float verticalLoad, float a, float stiffness, float staticCompression)
        {
            float f0 = verticalLoad * a - stiffness * staticCompression;
            return f0 > 0f ? f0 : 0f;
        }

        /// <summary>
        /// Rigidez (o amortiguamiento) real a lo largo del recorrido a partir de la "reducida"
        /// vertical en la rueda que da Cossalter (cap. 5, Fig. 5-10): k = kf·cos²ε, en general
        /// k = kRueda·a². Con la misma carga vertical, la horquilla inclinada y la suspensión
        /// vertical equivalente bajan lo mismo.
        /// </summary>
        public static float StiffnessFromWheelRate(float wheelRate, float a)
        {
            return wheelRate * a * a;
        }
    }
}