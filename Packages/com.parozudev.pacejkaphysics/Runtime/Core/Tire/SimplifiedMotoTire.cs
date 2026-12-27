// ============================================================================
//  SimplifiedMotoTire.cs
//  Fuerza lateral Fy, momento autoalineante Mz y momento de vuelco Mx de un
//  neumático de moto, con deriva (α), camber (γ) y fuerza longitudinal (Fx).
//  Pacejka, Tyre and Vehicle Dynamics, §11.2.4, ec. 11.32–11.60 (pág. 527–529).
//
//  Qué hace, en palabras:
//    1. Calcula las rigideces del neumático para la carga actual:
//       a la deriva (CFα), al camber (CFγ) y la estela neumática (tαo).
//    2. Calcula el pico de fuerza lateral D0 (= μ·Fz) y lo reduce si el
//       neumático también está frenando o acelerando: D = √(D0² − Fx²).
//       Es la "elipse de fricción" de Cossalter §2.7 metida en la fórmula.
//    3. Convierte el camber en un "desplazamiento" equivalente de la curva
//       (SH, SV): inclinar la rueda empuja la curva Fy(α) hacia un lado.
//    4. Evalúa la fórmula mágica (con E = 0) → Fy.
//    5. Mz = −(estela)·(fuerza de deriva) + (par de camber) − rc·Fx·tan γ.
//    6. Mx = −rc·Fz·tan γ (vuelco porque el contacto se desplaza por la corona).
//
//  Convención (ver Documentation~/Convenciones.md):
//    α > 0 → la rueda desliza hacia la derecha → Fy > 0 (hacia la izquierda).
//    γ > 0 → rueda inclinada hacia la izquierda → Fy > 0.
//    Ángulos en RADIANES.
//
//  Avisos:
//    - Mx: si en la Fase 3 aplicas Fz en el punto de contacto real del toro,
//      este Mx ya sale solo de la geometría. NO lo sumes otra vez.
//    - α y γ deberían ser los valores "transitorios" (α', γ') de la Fase 2.
//      De momento les pasamos los valores estacionarios.
//    - Válido sobre todo para deriva pequeña (hasta ~6–10°). Más allá, la
//      fuerza la decide el diseño de juego, no los datos.
// ============================================================================

using System;

namespace ParozuDev.PacejkaPhysics.Core
{
    /// <summary>
    /// Resultado del modelo lateral. Todo en ejes de contacto ISO (x adelante, y izquierda, z arriba).
    /// </summary>
    public struct LateralTireOutput
    {
        /// <summary>Fuerza lateral [N]. Positiva = hacia la izquierda.</summary>
        public float Fy;
        /// <summary>Momento autoalineante alrededor del eje vertical [N·m].</summary>
        public float Mz;
        /// <summary>Momento de vuelco alrededor del eje longitudinal [N·m]. Ver aviso sobre el contacto toroidal.</summary>
        public float Mx;
        /// <summary>Rigidez de deriva CFα actual [N/rad]. Útil para depurar y para la Fase 2.</summary>
        public float CorneringStiffness;
        /// <summary>Rigidez de camber CFγ actual [N/rad].</summary>
        public float CamberStiffness;
        /// <summary>Longitud de relajación σ [m] (11.39). La usará la Fase 2.</summary>
        public float RelaxationLength;
        /// <summary>Fuerza lateral máxima disponible D [N] (ya reducida por camber y por Fx).</summary>
        public float PeakForce;
    }

    /// <summary>
    /// Modelo de neumático de moto simplificado de Pacejka (§11.2.4).
    /// </summary>
    public static class SimplifiedMotoTire
    {
        /// <summary>
        /// Fracción máxima del pico lateral que puede "gastar" Fx.
        /// Evita √(negativo) cuando la rueda frena o acelera más de lo que el neumático da.
        /// </summary>
        private const float MaxFxFraction = 0.99f;

        /// <summary>
        /// Calcula Fy, Mz y Mx.
        /// </summary>
        /// <param name="alpha">Ángulo de deriva α [rad].</param>
        /// <param name="gamma">Ángulo de camber γ [rad] (inclinación de la rueda).</param>
        /// <param name="Fz">Carga vertical [N].</param>
        /// <param name="Fx">Fuerza longitudinal que ya está transmitiendo el neumático [N] (de LongitudinalMF).</param>
        /// <param name="p">Parámetros del neumático.</param>
        public static LateralTireOutput Evaluate(float alpha, float gamma, float Fz, float Fx, in SimplifiedMotoTireParams p)
        {
            // Rueda en el aire: todo a cero.
            if (Fz <= 0f)
                return default;

            float gamma2 = gamma * gamma;
            float dFz = Fz - p.Fz0; // diferencia de carga respecto a la nominal [N]

            // ---------------------------------------------------------------
            // 1) Rigideces lineales (11.32–11.39)
            // ---------------------------------------------------------------
            float CFalpha0 = p.d1 * p.Fz0 + p.d2 * dFz;       // rigidez de deriva sin camber
            float CFalpha  = CFalpha0 / (1f + p.d5 * gamma2);  // baja un poco con el camber
            float CFgamma  = p.d3 * Fz;                        // rigidez de camber
            float CMalpha  = p.e1 * Fz;                        // rigidez del momento autoalineante
            float CMgamma  = p.e2 * Fz;                        // rigidez del par de camber
            float rc       = p.e3;                             // radio de corona [m]
            float trail0   = CMalpha / CFalpha0;               // estela neumática en α = 0 [m]
            float sigma    = p.f1 * p.Fz0 + p.f2 * dFz;        // longitud de relajación [m]

            // ---------------------------------------------------------------
            // 2) Pico lateral y reducción por la fuerza longitudinal (11.40–11.44)
            // ---------------------------------------------------------------
            float C  = p.d8;
            float D0 = p.d4 * Fz / (1f + p.d7 * gamma2);       // pico sin Fx (baja con el camber)

            // Recortamos Fx para que la raíz no sea negativa.
            float maxFx = MaxFxFraction * D0;
            if (Fx >  maxFx) Fx =  maxFx;
            if (Fx < -maxFx) Fx = -maxFx;

            float D = MathF.Sqrt(D0 * D0 - Fx * Fx);           // pico disponible con Fx (elipse)
            float B = CFalpha / (C * D0);                      // rigidez de la curva: B·C·D0 = CFα

            // ---------------------------------------------------------------
            // 3) El camber como desplazamiento de la curva (11.45–11.48)
            // ---------------------------------------------------------------
            float SHf = CFgamma * gamma / CFalpha;             // deriva "equivalente" al camber
            float SV  = p.d6 * Fz * gamma * D / D0;            // desplazamiento vertical
            float SH  = SHf - SV / CFalpha;                    // desplazamiento horizontal total

            // Con Fx ≠ 0 la curva se "estira" (D0/D) para que la pendiente no cambie.
            float ratio      = D0 / D;
            float alphaFeq   = ratio * (alpha + SHf) - SHf;

            // ---------------------------------------------------------------
            // 4) Fuerza lateral total (11.49)
            // ---------------------------------------------------------------
            float Fy = MagicFormula.Evaluate(alphaFeq + SH, B, C, D, 0f) + SV;

            // ---------------------------------------------------------------
            // 5) Momento autoalineante Mz (11.50–11.59)
            // ---------------------------------------------------------------
            // La estela solo multiplica la parte de la fuerza debida a la deriva (sin camber).
            float alphaEq0 = ratio * alpha;
            float FyAlpha  = MagicFormula.Evaluate(alphaEq0, B, C, D, 0f);

            float Bt = p.e7;
            float Ct = p.e8;
            float Br = p.e9  / (1f + p.e4 * gamma2);
            float Cr = p.e10 / (1f + p.e5 * gamma2);

            // Estela: máxima en α = 0 y cae al aumentar la deriva (Cossalter Fig. 2-25).
            float trail = trail0 * MathF.Cos(Ct * MathF.Atan(Bt * alphaEq0)) / (1f + p.e5 * gamma2);

            // Par residual por camber (twisting torque): crece con γ y se apaga con la deriva.
            float MzrAtZeroSlip = CMgamma * MathF.Atan(p.e6 * gamma) / p.e6;
            float Mzr = MzrAtZeroSlip * MathF.Cos(Cr * MathF.Atan(Br * alphaEq0));

            float tanGamma = MathF.Tan(gamma);
            float Mz = -trail * FyAlpha + Mzr - rc * Fx * tanGamma;

            // ---------------------------------------------------------------
            // 6) Momento de vuelco Mx (11.60)
            // ---------------------------------------------------------------
            float Mx = -rc * Fz * tanGamma;

            return new LateralTireOutput
            {
                Fy = Fy,
                Mz = Mz,
                Mx = Mx,
                CorneringStiffness = CFalpha,
                CamberStiffness = CFgamma,
                RelaxationLength = sigma,
                PeakForce = D,
            };
        }
    }
}