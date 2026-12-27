// ============================================================================
//  MotoMFLateral.cs  —  Fase 6.1
//  Fuerza lateral pura (sin Fx) de la Magic Formula de moto:
//  Pacejka, Tyre and Vehicle Dynamics, §11.6.1, ec. 11.E19–E32
//  (De Vries y Pacejka, 1998).
//
//  La diferencia con la Magic Formula de coche (4.E19) es que la deriva y el
//  camber entran por separado, cada uno con su propio "arcotangente", y se
//  suman DENTRO del seno:
//
//    Fy0 = Dy·sin[ Cy·atan{By·αy − Ey·(By·αy − atan(By·αy))}
//                + Cγ·atan{Bγ·γ  − Eγ·(Bγ·γ  − atan(Bγ·γ ))} ]     (11.E19)
//
//  Así la curva Fy(α) se desplaza de lado con el camber (Fig. 11.30) y sigue
//  bien hasta camber grandes (> 30°), aunque solo para deriva de hasta ~6°.
//  Cy + Cγ < 2 para que la fuerza no cambie de signo con α y γ grandes.
//
//    αy  = α + SHy,  SHy = pHy1                                   (11.E20, E28)
//    Dy  = μy·Fz,    μy = pDy1·exp(pDy2·dfz)/(1 + pDy3·γ²)·λμy     (11.E22, E23)
//    Ey  = pEy1 + pEy2·γ² + (pEy3 + pEy4·γ)·sgn(αy)    (≤ 1)       (11.E24)
//    Kyα0 = pKy1·Fz0·sin[pKy2·atan{Fz/((pKy3 + pKy4·γ²)·Fz0)}]·λKyα (11.E25)
//    Kyα = Kyα0/(1 + pKy5·γ²)                                     (11.E26)
//    By  = Kyα/(Cy·Dy)                                            (11.E27)
//    Kyγ = (pKy6 + pKy7·dfz)·Fz·λKyγ                              (11.E30)
//    Bγ  = Kyγ/(Cγ·Dy)                                            (11.E32)
//    dfz = (Fz − Fz0)/Fz0                                         (4.E2)
//
//  Kyα y Kyγ son las pendientes en el origen (rigideces de deriva y camber,
//  CFα y CFγ en Cossalter): dFy/dα en α = γ = 0 es By·Cy·Dy = Kyα.
//
//  Convención (Documentation~/Convenciones.md): α > 0 y γ > 0 → Fy > 0
//  (hacia la izquierda). Ángulos en radianes.
// ============================================================================

using System;

namespace ParozuDev.PacejkaPhysics.Core
{
    /// <summary>Fuerza lateral pura de la Magic Formula de moto (Pacejka 11.E19–E32).</summary>
    public static class MotoMFLateral
    {
        /// <summary>Evita dividir por cero en B = K/(C·D) (εy de Pacejka).</summary>
        private const float Eps = 1e-6f;

        /// <summary>
        /// Fy0 [N] para deriva <paramref name="alpha"/> y camber <paramref name="gamma"/> [rad] con carga Fz [N].
        /// </summary>
        public static float PureFy(float alpha, float gamma, float Fz, in MotoMFLateralParams p)
        {
            if (Fz <= 0f || p.Fz0 <= 0f) return 0f;
            Coefficients(gamma, Fz, p, out float Cy, out float Dy, out float By,
                         out float Cg, out float Bg, out float Eg);

            float ay = alpha + p.pHy1;
            float Ey = CurvatureY(ay, gamma, p);

            float x = By * ay;
            float slipPart = Cy * MathF.Atan(x - Ey * (x - MathF.Atan(x)));
            float g = Bg * gamma;
            float camberPart = Cg * MathF.Atan(g - Eg * (g - MathF.Atan(g)));
            return Dy * MathF.Sin(slipPart + camberPart);
        }

        /// <summary>Fy0 con γ = 0: la parte "de deriva" que usa el momento autoalineante (11.E34).</summary>
        public static float PureFyNoCamber(float alpha, float Fz, in MotoMFLateralParams p)
            => PureFy(alpha, 0f, Fz, p);

        /// <summary>Rigidez de deriva Kyα [N/rad] (11.E25–E26): pendiente de Fy(α) en α = 0 con γ = 0.</summary>
        public static float CorneringStiffness(float gamma, float Fz, in MotoMFLateralParams p)
        {
            if (Fz <= 0f || p.Fz0 <= 0f) return 0f;
            float g2 = gamma * gamma;
            float k0 = p.pKy1 * p.Fz0 * MathF.Sin(p.pKy2 * MathF.Atan(Fz / ((p.pKy3 + p.pKy4 * g2) * p.Fz0))) * p.lambdaKyAlpha;
            return k0 / (1f + p.pKy5 * g2);
        }

        /// <summary>Rigidez de camber Kyγ [N/rad] (11.E30): pendiente de Fy(γ) en α = γ = 0.</summary>
        public static float CamberStiffness(float Fz, in MotoMFLateralParams p)
        {
            if (Fz <= 0f || p.Fz0 <= 0f) return 0f;
            float dfz = (Fz - p.Fz0) / p.Fz0;
            return (p.pKy6 + p.pKy7 * dfz) * Fz * p.lambdaKyGamma;
        }

        /// <summary>Pico Dy = μy·Fz [N] (11.E22–E23).</summary>
        public static float PeakForce(float gamma, float Fz, in MotoMFLateralParams p)
        {
            if (Fz <= 0f || p.Fz0 <= 0f) return 0f;
            float dfz = (Fz - p.Fz0) / p.Fz0;
            float mu = p.pDy1 * MathF.Exp(p.pDy2 * dfz) / (1f + p.pDy3 * gamma * gamma) * p.lambdaMuY;
            return mu * Fz;
        }

        /// <summary>
        /// Rigidez lateral de la carcasa c_y [N/m] a la velocidad V (Sharp et al. 2004:
        /// σα/Kyα = c0 + c1·V + c2·V²). Si los coeficientes están a cero, 0 (que lo decida el llamador).
        /// </summary>
        public static float CarcassStiffness(float speed, in MotoMFLateralParams p)
        {
            float v = MathF.Abs(speed);
            float c = p.relaxC0 + p.relaxC1 * v + p.relaxC2 * v * v;
            return c > 1e-9f ? 1f / c : 0f;
        }

        /// <summary>Ey (11.E24), limitada a ≤ 1.</summary>
        private static float CurvatureY(float ay, float gamma, in MotoMFLateralParams p)
        {
            float sgn = ay > 0f ? 1f : ay < 0f ? -1f : 0f;
            float Ey = p.pEy1 + p.pEy2 * gamma * gamma + (p.pEy3 + p.pEy4 * gamma) * sgn;
            return Ey < 1f ? Ey : 1f;
        }

        private static void Coefficients(float gamma, float Fz, in MotoMFLateralParams p,
                                         out float Cy, out float Dy, out float By,
                                         out float Cg, out float Bg, out float Eg)
        {
            Cy = p.pCy1;
            Cg = p.pCy2;
            // Cy + Cγ < 2: si no, a deriva y camber grandes la fuerza cambia de signo.
            if (Cy + Cg >= 2f) Cg = 1.999f - Cy;
            Dy = PeakForce(gamma, Fz, p);
            By = CorneringStiffness(gamma, Fz, p) / (Cy * Dy + Eps);
            Bg = CamberStiffness(Fz, p) / (Cg * Dy + Eps);
            Eg = p.pEy5 < 1f ? p.pEy5 : 1f;
        }
    }
}