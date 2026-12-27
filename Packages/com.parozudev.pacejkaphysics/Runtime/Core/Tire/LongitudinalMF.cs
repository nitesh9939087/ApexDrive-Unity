// ============================================================================
//  LongitudinalMF.cs
//  Fuerza longitudinal pura Fx (tracción y frenada, sin deriva lateral).
//  Pacejka, Tyre and Vehicle Dynamics, ecuaciones 11.E9–E16 (pág. 579–580).
//
//  Qué hace:
//    Recibe el deslizamiento longitudinal κ y la carga vertical Fz, y devuelve
//    la fuerza que el suelo hace sobre el neumático en la dirección de avance.
//
//  Convención (ver Documentation~/Convenciones.md):
//    κ > 0 → la rueda gira más rápido que el suelo → tracción → Fx > 0.
//    κ < 0 → la rueda gira más lento               → frenada  → Fx < 0.
//    κ = −1 → rueda bloqueada.
//
//  Qué NO hace todavía:
//    - Desplazamientos SHx y SVx (11.E17–E18): se dejan a 0. La resistencia a
//      la rodadura se calculará aparte (paso 1.4).
//    - Deslizamiento combinado con la deriva (11.E50–E57): llegará después.
// ============================================================================

namespace ParozuDev.PacejkaPhysics.Core
{
    /// <summary>
    /// Magic Formula longitudinal en deslizamiento puro.
    /// </summary>
    public static class LongitudinalMF
    {
        /// <summary>Número muy pequeño para no dividir nunca entre cero.</summary>
        private const float Epsilon = 1e-6f;

        /// <summary>
        /// Calcula la fuerza longitudinal pura Fx0.
        /// </summary>
        /// <param name="kappa">Deslizamiento longitudinal κ (adimensional).</param>
        /// <param name="Fz">Carga vertical sobre el neumático [N].</param>
        /// <param name="p">Parámetros del neumático (se pasa con 'in' para no copiarlo).</param>
        /// <returns>Fuerza longitudinal [N]. Positiva = tracción.</returns>
        public static float PureFx(float kappa, float Fz, in LongitudinalMFParams p)
        {
            // 1) Rueda en el aire: sin carga no hay fuerza.
            if (Fz <= 0f)
                return 0f;

            // 2) Incremento de carga normalizado (4.E2).
            //    dfz = 0 a carga nominal; 0.5 = un 50 % más cargado.
            float dfz = (Fz - p.Fz0) / p.Fz0;

            // 3) Factor de forma C (11.E11).
            float Cx = p.pCx1;

            // 4) Coeficiente de fricción μ y valor de pico D (11.E12–E13).
            //    μ baja un poco al aumentar la carga (pDx2 suele ser negativo).
            float mu = (p.pDx1 + p.pDx2 * dfz) * p.lambdaMuX;
            float Dx = mu * Fz;

            // 5) Rigidez longitudinal Kx = pendiente de Fx en κ = 0 (11.E15).
            float Kx = SlipStiffness(Fz, p);

            // 6) Factor de rigidez B, despejado de K = B·C·D (11.E16).
            float Bx = Kx / (Cx * Dx + Epsilon);

            // 7) Curvatura E (11.E14). Distinta en tracción y frenada por pEx4.
            //    Se recorta a 1 porque con E > 1 la curva se deforma.
            float Ex = (p.pEx1 + p.pEx2 * dfz + p.pEx3 * dfz * dfz) * (1f - p.pEx4 * Sign(kappa));
            if (Ex > 1f)
                Ex = 1f;

            // 8) Fórmula mágica (11.E9).
            return MagicFormula.Evaluate(kappa, Bx, Cx, Dx, Ex);
        }

        /// <summary>
        /// Rigidez longitudinal Kx = ∂Fx/∂κ en κ = 0 [N] (11.E15).
        /// Crece con la carga, de forma algo no lineal (por el exp).
        /// La usa también TransientSlip para calcular la longitud de relajación longitudinal.
        /// </summary>
        /// <param name="Fz">Carga vertical [N].</param>
        /// <param name="p">Parámetros del neumático.</param>
        public static float SlipStiffness(float Fz, in LongitudinalMFParams p)
        {
            if (Fz <= 0f)
                return 0f;
            float dfz = (Fz - p.Fz0) / p.Fz0;
            return Fz * (p.pKx1 + p.pKx2 * dfz) * System.MathF.Exp(p.pKx3 * dfz) * p.lambdaKx;
        }

        /// <summary>
        /// Fuerza longitudinal máxima (pico) Dx = μx·Fz [N] (11.E12–E13).
        /// </summary>
        public static float PeakForce(float Fz, in LongitudinalMFParams p)
        {
            if (Fz <= 0f)
                return 0f;
            float dfz = (Fz - p.Fz0) / p.Fz0;
            return (p.pDx1 + p.pDx2 * dfz) * p.lambdaMuX * Fz;
        }

        /// <summary>
        /// Signo de un número: −1, 0 o +1.
        /// No usamos MathF.Sign porque lanza una excepción si recibe NaN.
        /// </summary>
        private static float Sign(float v)
        {
            if (v > 0f) return 1f;
            if (v < 0f) return -1f;
            return 0f;
        }
    }
}