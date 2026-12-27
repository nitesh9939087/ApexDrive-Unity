// ============================================================================
//  MotoMFCombined.cs  —  Fase 6.2
//  Deslizamiento combinado de la Magic Formula de moto: cuánto pierde la
//  fuerza longitudinal al derivar, y la lateral al frenar o acelerar.
//  Pacejka, Tyre and Vehicle Dynamics, §11.6.1, ec. 11.E50–E67.
//
//  En vez de una "elipse de fricción" impuesta, cada fuerza pura se multiplica
//  por una función de peso G (≤ 1) con forma de coseno:
//
//    Fx = Gxα·Fx0(κ)                                            (11.E50)
//    Gxα = cos[Cxα·atan(Bxα·αS)] / cos[Cxα·atan(Bxα·SHxα)]      (11.E51–E52)
//    αS = α + SHxα,  Bxα = (rBx1 + rBx3·γ²)·cos[atan(rBx2·κ)],  Cxα = rCx1
//
//    Fy = Gyκ·Fy0(α, γ) + SVyκ                                  (11.E58)
//    Gyκ = cos[Cyκ·atan(Byκ·κS)] / cos[Cyκ·atan(Byκ·SHyκ)]      (11.E59–E60)
//    κS = κ + SHyκ,  Byκ = (rBy1 + rBy4·γ²)·cos[atan{rBy2·(α − rBy3)}],  Cyκ = rCy1
//    SVyκ = DVyκ·sin[rVy5·atan(rVy6·κ)]                          (11.E66)
//    DVyκ = μy·Fz·(rVy1 + rVy2·dfz + rVy3·γ)·cos[atan(rVy4·α)]   (11.E67)
//
//  Lo que hace la forma "cos(atan)": con poca deriva el factor Gxα ≈ 1 y casi
//  no se pierde fuerza longitudinal; según crece la deriva cae suavemente. El
//  cos[atan(rBx2·κ)] dentro de Bxα hace que, con la rueda ya muy frenada (κ
//  grande), la deriva le quite menos: la fuerza ya está en la zona de deslizar.
//
//  Convención: κ > 0 tracción, α > 0 → Fy > 0, radianes.
// ============================================================================

using System;

namespace ParozuDev.PacejkaPhysics.Core
{
    /// <summary>Coeficientes del deslizamiento combinado (11.E50–E67).</summary>
    [Serializable]
    public struct MotoMFCombinedParams
    {
        // --- Fx con deriva (11.E54–E57) ---------------------------------------
        /// <summary>rBx1: rigidez de la caída de Fx con la deriva.</summary>
        public float rBx1;
        /// <summary>rBx2: cuánto suaviza esa caída un κ grande.</summary>
        public float rBx2;
        /// <summary>rBx3: variación con γ².</summary>
        public float rBx3;
        /// <summary>rCx1 = Cxα: forma.</summary>
        public float rCx1;
        /// <summary>rHx1 = SHxα: desplazamiento [rad].</summary>
        public float rHx1;

        // --- Fy con κ (11.E62–E67) ---------------------------------------------
        /// <summary>rBy1: rigidez de la caída de Fy con κ.</summary>
        public float rBy1;
        /// <summary>rBy2: cuánto suaviza esa caída la deriva.</summary>
        public float rBy2;
        /// <summary>rBy3: desplazamiento de esa dependencia con α [rad].</summary>
        public float rBy3;
        /// <summary>rBy4: variación con γ².</summary>
        public float rBy4;
        /// <summary>rCy1 = Cyκ: forma.</summary>
        public float rCy1;
        /// <summary>rHy1 = SHyκ: desplazamiento.</summary>
        public float rHy1;
        /// <summary>rVy1–rVy6: Fy "inducida por κ" (SVyκ). 0 en el preset.</summary>
        public float rVy1, rVy2, rVy3, rVy4, rVy5, rVy6;

        /// <summary>λxα, λyκ: escalas de Bxα y Byκ (más alto = más pérdida).</summary>
        public float lambdaXAlpha, lambdaYKappa;

        /// <summary>
        /// Sharp, Evangelou y Limebeer (2004), §4.4: ajustados al 160/70 ZR17 de Pacejka (Fig. 11.31)
        /// y usados por ellos también para el 120/70 y el 180/55 (no hay medidas propias de esos).
        /// Sin términos de camber ni SVyκ.
        /// </summary>
        public static MotoMFCombinedParams Sharp2004 => new MotoMFCombinedParams
        {
            rBx1 = 13.476f, rBx2 = 11.354f, rBx3 = 0f, rCx1 = 1.1231f, rHx1 = 0f,
            rBy1 = 7.7856f, rBy2 = 8.1697f, rBy3 = -0.05914f, rBy4 = 0f, rCy1 = 1.0533f, rHy1 = 0f,
            rVy1 = 0f, rVy2 = 0f, rVy3 = 0f, rVy4 = 0f, rVy5 = 0f, rVy6 = 0f,
            lambdaXAlpha = 1f, lambdaYKappa = 1f,
        };
    }

    /// <summary>Deslizamiento combinado de la Magic Formula de moto (Pacejka 11.E50–E67).</summary>
    public static class MotoMFCombined
    {
        /// <summary>Gxα (11.E51): parte de Fx0 que queda con deriva α. Entre 0 y 1.</summary>
        public static float WeightX(float alpha, float kappa, float gamma, in MotoMFCombinedParams r)
        {
            float B = (r.rBx1 + r.rBx3 * gamma * gamma) * MathF.Cos(MathF.Atan(r.rBx2 * kappa)) * r.lambdaXAlpha;
            float C = r.rCx1;
            float G0 = MathF.Cos(C * MathF.Atan(B * r.rHx1));
            float G = MathF.Cos(C * MathF.Atan(B * (alpha + r.rHx1))) / (G0 != 0f ? G0 : 1f);
            // Pacejka pide G > 0: con Cxα > 1 el coseno se haría negativo a deriva muy grande
            // (> ~25° con el preset), fuera de donde vale el modelo.
            return G < 0f ? 0f : G > 1f ? 1f : G;
        }

        /// <summary>Gyκ (11.E59): parte de Fy0 que queda con deslizamiento longitudinal κ. Entre 0 y 1.</summary>
        public static float WeightY(float alpha, float kappa, float gamma, in MotoMFCombinedParams r)
        {
            float B = (r.rBy1 + r.rBy4 * gamma * gamma) * MathF.Cos(MathF.Atan(r.rBy2 * (alpha - r.rBy3))) * r.lambdaYKappa;
            float C = r.rCy1;
            float G0 = MathF.Cos(C * MathF.Atan(B * r.rHy1));
            float G = MathF.Cos(C * MathF.Atan(B * (kappa + r.rHy1))) / (G0 != 0f ? G0 : 1f);
            return G < 0f ? 0f : G > 1f ? 1f : G;
        }

        /// <summary>SVyκ [N] (11.E66–E67): fuerza lateral que aparece solo por κ (0 con el preset).</summary>
        public static float KappaInducedFy(float alpha, float kappa, float gamma, float Fz, float muY, float Fz0,
                                           in MotoMFCombinedParams r)
        {
            if (Fz <= 0f || Fz0 <= 0f) return 0f;
            float dfz = (Fz - Fz0) / Fz0;
            float D = muY * Fz * (r.rVy1 + r.rVy2 * dfz + r.rVy3 * gamma) * MathF.Cos(MathF.Atan(r.rVy4 * alpha));
            return D * MathF.Sin(r.rVy5 * MathF.Atan(r.rVy6 * kappa));
        }

        /// <summary>Fx combinada (11.E50) a partir de la pura Fx0 = Fx(κ).</summary>
        public static float Fx(float Fx0, float alpha, float kappa, float gamma, in MotoMFCombinedParams r)
            => WeightX(alpha, kappa, gamma, r) * Fx0;

        /// <summary>Fy combinada (11.E58) a partir de la pura Fy0 = Fy(α, γ).</summary>
        public static float Fy(float Fy0, float alpha, float kappa, float gamma, float Fz, in MotoMFLateralParams lat,
                               in MotoMFCombinedParams r)
        {
            float muY = Fz > 0f ? MotoMFLateral.PeakForce(gamma, Fz, lat) / Fz : 0f;
            return WeightY(alpha, kappa, gamma, r) * Fy0 + KappaInducedFy(alpha, kappa, gamma, Fz, muY, lat.Fz0, r);
        }
    }
}