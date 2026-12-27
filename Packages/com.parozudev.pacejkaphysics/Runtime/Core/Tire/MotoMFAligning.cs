// ============================================================================
//  MotoMFAligning.cs  —  Fase 6.3
//  Momento autoalineante Mz de la Magic Formula de moto, puro y combinado:
//  Pacejka, Tyre and Vehicle Dynamics, §11.6.1, ec. 11.E33–E49 y E71–E79.
//
//  Dos partes, más una tercera opcional:
//
//    Mz = M'z + Mzr + s·Fx                                          (11.E71)
//
//  1) M'z = −t·F'y: la estela neumática t por la fuerza lateral. En la versión
//     de moto la fuerza es SOLO la que viene de la deriva (Fy con γ = 0): el
//     empuje del camber no lleva estela (11.E34, E72–E75). Es la diferencia
//     principal con la MF de coche.
//       t = Dt·cos[Ct·atan{Bt·αt − Et·(Bt·αt − atan(Bt·αt))}]·cos α (11.E35, E73)
//       Bt = (qBz1 + qBz2·dfz + qBz3·dfz²)·(1 + qBz5·|γ| + qBz6·γ²)  (11.E41)
//       Ct = qCz1                                                    (11.E42)
//       Dt = Fz·(R0/Fz0)·(qDz1 + qDz2·dfz)·(1 + qDz3·|γ| + qDz4·γ²)·λt (11.E43–E44)
//       Et = (qEz1 + qEz2·dfz + qEz3·dfz²)·{1 + (qEz4 + qEz5·γ)·(2/π)·atan(Bt·Ct·αt)} (11.E45)
//  2) Mzr: el "par residual", aquí sobre todo el par de camber (twisting
//     torque de Cossalter), que empuja la rueda hacia dentro de la curva:
//       Mzr = Dr·cos[atan(Br·αr)],  αr = α + SHr                    (11.E37–E38)
//       SHr = qHz1 + qHz2·dfz + (qHz3 + qHz4·dfz)·γ                  (11.E40)
//       Br = qBz9 + qBz10·By·Cy                                      (11.E46)
//       Dr = Fz·R0·{(qDz6 + qDz7·dfz)·λMr + (qDz8 + qDz9·dfz)·γz
//                   + (qDz10 + qDz11·dfz)·γz·|γz|}·cos α            (11.E47)
//  3) s·Fx: momento de Fx por el desplazamiento lateral del contacto (11.E77).
//     Con nuestro contacto toroidal la fuerza YA se aplica en el punto de
//     contacto real (desplazado por la corona), así que ese momento sale solo
//     de la geometría: en los presets ssz = 0 para no contarlo dos veces.
//
//  Con deslizamiento combinado, α se sustituye por un α equivalente que también
//  "ve" el κ (11.E78–E79):  α_eq = √(α² + (Kxκ/Kyα)²·κ²)·sgn(α).
//
//  R0: en Pacejka es el radio de la rueda; en el ajuste de Sharp, Evangelou y
//  Limebeer (2004) es el radio de la corona del neumático (0,06 y 0,09 m). Con
//  sus parámetros hay que usar el suyo.
//
//  Mx y My (11.E69–E70) no se añaden: el vuelco lo da el contacto toroidal
//  (como en el modelo simplificado) y la rodadura sigue con Cooper; la fuente
//  de los presets no trae esos parámetros.
//
//  Convención: α > 0 → Fy > 0 y M'z < 0 (autoalineante); γ > 0 → Mzr > 0.
// ============================================================================

using System;

namespace ParozuDev.PacejkaPhysics.Core
{
    /// <summary>Coeficientes del momento autoalineante de la MF de moto (11.E33–E49, E71–E79).</summary>
    [Serializable]
    public struct MotoMFAligningParams
    {
        /// <summary>Radio R0 [m] de las fórmulas de Dt y Dr (en los presets, el de la corona).</summary>
        public float R0;

        /// <summary>qBz1–qBz3: rigidez Bt de la estela y su variación con la carga.</summary>
        public float qBz1, qBz2, qBz3;
        /// <summary>qBz5, qBz6: variación de Bt con |γ| y γ².</summary>
        public float qBz5, qBz6;
        /// <summary>qBz9, qBz10: Br del par residual (11.E46).</summary>
        public float qBz9, qBz10;
        /// <summary>qCz1 = Ct: forma de la estela.</summary>
        public float qCz1;
        /// <summary>qDz1, qDz2: estela a carga nominal (en R0) y su variación con la carga.</summary>
        public float qDz1, qDz2;
        /// <summary>qDz3, qDz4: variación de la estela con |γ| y γ².</summary>
        public float qDz3, qDz4;
        /// <summary>qDz6, qDz7: par residual sin camber.</summary>
        public float qDz6, qDz7;
        /// <summary>qDz8, qDz9: par de camber (lineal en γ) y su variación con la carga.</summary>
        public float qDz8, qDz9;
        /// <summary>qDz10, qDz11: par de camber (en γ·|γ|) y su variación con la carga.</summary>
        public float qDz10, qDz11;
        /// <summary>qEz1–qEz3: curvatura Et; qEz4, qEz5: su asimetría (con γ).</summary>
        public float qEz1, qEz2, qEz3, qEz4, qEz5;
        /// <summary>qHz1–qHz4: desplazamiento SHr del par residual.</summary>
        public float qHz1, qHz2, qHz3, qHz4;
        /// <summary>ssz1–ssz4: brazo s de Fx (11.E77). 0 con contacto toroidal.</summary>
        public float ssz1, ssz2, ssz3, ssz4;

        /// <summary>λt: escala la estela neumática.</summary>
        public float lambdaT;
        /// <summary>λMr: escala el par residual sin camber.</summary>
        public float lambdaMr;
        /// <summary>λKzγ: escala el camber que entra en el par residual (γz = γ·λKzγ).</summary>
        public float lambdaKzGamma;

        /// <summary>Delantero 120/70 ZR17 (Sharp, Evangelou y Limebeer, 2004).</summary>
        public static MotoMFAligningParams SharpFront120_70 => new MotoMFAligningParams
        {
            R0 = 0.06f,
            qBz1 = 10.486f, qBz2 = -0.001154f, qBz3 = 0f, qBz5 = -0.68973f, qBz6 = 1.0411f,
            qBz9 = 27.445f, qBz10 = -1.0792f,
            qCz1 = 1.0917f,
            qDz1 = 0.19796f, qDz2 = 0.06563f, qDz3 = 0.2199f, qDz4 = 0.21866f,
            qDz6 = 0f, qDz7 = 0f, qDz8 = 0.3682f, qDz9 = 0.1218f, qDz10 = 0.25439f, qDz11 = -0.17873f,
            qEz1 = -0.91586f, qEz2 = 0.11625f, qEz3 = 0f, qEz4 = 0f, qEz5 = 1.4387f,
            qHz1 = 0f, qHz2 = 0f, qHz3 = -0.003789f, qHz4 = -0.01557f,
            ssz1 = 0f, ssz2 = 0f, ssz3 = 0f, ssz4 = 0f,
            lambdaT = 1f, lambdaMr = 1f, lambdaKzGamma = 1f,
        };

        /// <summary>
        /// Trasero 180/55 ZR17 (Sharp, Evangelou y Limebeer, 2004). R0 = 0,09 m como en su texto
        /// (en su tabla aparece 0,095).
        /// </summary>
        public static MotoMFAligningParams SharpRear180_55 => new MotoMFAligningParams
        {
            R0 = 0.09f,
            qBz1 = 10.041f, qBz2 = -1.61e-8f, qBz3 = 0f, qBz5 = -0.76784f, qBz6 = 0.73422f,
            qBz9 = 16.39f, qBz10 = -0.35549f,
            qCz1 = 1.3153f,
            qDz1 = 0.26331f, qDz2 = 0.030987f, qDz3 = -0.62013f, qDz4 = 0.98524f,
            qDz6 = 0f, qDz7 = 0f, qDz8 = 0.50453f, qDz9 = 0.36312f, qDz10 = -0.19168f, qDz11 = -0.40709f,
            qEz1 = -0.19924f, qEz2 = -0.017638f, qEz3 = 0f, qEz4 = 0f, qEz5 = 3.6511f,
            qHz1 = 0f, qHz2 = 0f, qHz3 = -0.028448f, qHz4 = -0.009862f,
            ssz1 = 0f, ssz2 = 0f, ssz3 = 0f, ssz4 = 0f,
            lambdaT = 1f, lambdaMr = 1f, lambdaKzGamma = 1f,
        };
    }

    /// <summary>Resultado del momento autoalineante, por partes (para depurar y para la telemetría).</summary>
    public struct MotoMFAligningOutput
    {
        /// <summary>Mz total [N·m].</summary>
        public float Mz;
        /// <summary>M'z = −t·F'y [N·m] (estela por la fuerza de deriva).</summary>
        public float MzTrail;
        /// <summary>Mzr [N·m] (par residual: sobre todo el de camber).</summary>
        public float MzResidual;
        /// <summary>Estela neumática t [m].</summary>
        public float Trail;
    }

    /// <summary>Momento autoalineante de la Magic Formula de moto (Pacejka 11.E33–E49, E71–E79).</summary>
    public static class MotoMFAligning
    {
        private const float Eps = 1e-6f;

        /// <summary>Mz puro (sin κ ni Fx): 11.E33–E49.</summary>
        public static MotoMFAligningOutput Pure(float alpha, float gamma, float Fz,
                                                in MotoMFLateralParams lat, in MotoMFAligningParams q)
        {
            var comb = default(MotoMFCombinedParams);   // sin κ no hace falta: Gyκ = 1
            return Combined(alpha, 0f, gamma, Fz, 0f, 0f, 0f, lat, comb, q);
        }

        /// <summary>
        /// Mz con deslizamiento combinado (11.E71–E79).
        /// </summary>
        /// <param name="alpha">Deriva [rad].</param>
        /// <param name="kappa">Deslizamiento longitudinal.</param>
        /// <param name="gamma">Camber [rad].</param>
        /// <param name="Fz">Carga [N].</param>
        /// <param name="Fx">Fuerza longitudinal combinada [N] (para s·Fx).</param>
        /// <param name="Fy">Fuerza lateral combinada [N] (para s).</param>
        /// <param name="Kxk">Rigidez longitudinal Kxκ [N] (para el α equivalente); 0 si κ = 0.</param>
        public static MotoMFAligningOutput Combined(float alpha, float kappa, float gamma, float Fz, float Fx, float Fy,
                                                    float Kxk, in MotoMFLateralParams lat, in MotoMFCombinedParams comb,
                                                    in MotoMFAligningParams q)
        {
            var o = new MotoMFAligningOutput();
            if (Fz <= 0f || lat.Fz0 <= 0f) return o;

            float Fz0 = lat.Fz0;
            float dfz = (Fz - Fz0) / Fz0;
            float absG = MathF.Abs(gamma);
            float cosA = MathF.Cos(alpha);

            // --- α equivalentes (11.E78–E79) -------------------------------------
            float Kya = MotoMFLateral.CorneringStiffness(gamma, Fz, lat) + Eps;
            float ratio = Kxk / Kya;
            float SHr = q.qHz1 + q.qHz2 * dfz + (q.qHz3 + q.qHz4 * dfz) * gamma;
            float at = alpha;
            float ar = alpha + SHr;
            float atEq = Equivalent(at, ratio, kappa);
            float arEq = Equivalent(ar, ratio, kappa);

            // --- Estela neumática (11.E35, E41–E45, E73) ---------------------------
            float Bt = (q.qBz1 + q.qBz2 * dfz + q.qBz3 * dfz * dfz) * (1f + q.qBz5 * absG + q.qBz6 * gamma * gamma);
            if (Bt < Eps) Bt = Eps;
            float Ct = q.qCz1;
            float Dt = Fz * (q.R0 / Fz0) * (q.qDz1 + q.qDz2 * dfz) * (1f + q.qDz3 * absG + q.qDz4 * gamma * gamma) * q.lambdaT;
            float Et = (q.qEz1 + q.qEz2 * dfz + q.qEz3 * dfz * dfz)
                       * (1f + (q.qEz4 + q.qEz5 * gamma) * (2f / MathF.PI) * MathF.Atan(Bt * Ct * at));
            if (Et > 1f) Et = 1f;
            float x = Bt * atEq;
            float t = Dt * MathF.Cos(Ct * MathF.Atan(x - Et * (x - MathF.Atan(x)))) * cosA;

            // --- Fuerza de deriva sin camber (11.E74–E75) --------------------------
            float Fy0g0 = MotoMFLateral.PureFy(alpha, 0f, Fz, lat);
            float Gyk = kappa != 0f ? MotoMFCombined.WeightY(alpha, kappa, gamma, comb) : 1f;
            // F'y = Fy,γ=0 − SVyκ con Fy,γ=0 = Gyκ·Fy0,γ=0 (11.E74–E75): la Fy inducida por κ no lleva estela.
            float FyPrime = Gyk * Fy0g0;

            o.Trail = t;
            o.MzTrail = -t * FyPrime;

            // --- Par residual (11.E37, E46–E47, E76) -------------------------------
            float Dy = MotoMFLateral.PeakForce(gamma, Fz, lat) + Eps;
            float ByCy = Kya / Dy;
            float Br = q.qBz9 + q.qBz10 * ByCy;
            float gz = gamma * q.lambdaKzGamma;
            float Dr = Fz * q.R0 * ((q.qDz6 + q.qDz7 * dfz) * q.lambdaMr + (q.qDz8 + q.qDz9 * dfz) * gz
                                    + (q.qDz10 + q.qDz11 * dfz) * gz * MathF.Abs(gz)) * cosA * lat.lambdaMuY;
            o.MzResidual = Dr * MathF.Cos(MathF.Atan(Br * arEq));

            // --- Brazo de Fx (11.E77) ---------------------------------------------
            float s = q.R0 * (q.ssz1 + q.ssz2 * (Fy / Fz0) + (q.ssz3 + q.ssz4 * dfz) * gamma);

            o.Mz = o.MzTrail + o.MzResidual + s * Fx;
            return o;
        }

        /// <summary>Kzγ0 = Fz·R0·(qDz8 + qDz9·dfz) [N·m/rad] (11.E49): pendiente de Mz con γ en α = γ = 0.</summary>
        public static float CamberMomentStiffness(float Fz, in MotoMFLateralParams lat, in MotoMFAligningParams q)
        {
            if (Fz <= 0f || lat.Fz0 <= 0f) return 0f;
            float dfz = (Fz - lat.Fz0) / lat.Fz0;
            return Fz * q.R0 * (q.qDz8 + q.qDz9 * dfz) * q.lambdaKzGamma;
        }

        /// <summary>Estela neumática a deriva cero Dt0 [m] (11.E43–E44 con γ = 0).</summary>
        public static float TrailAtZero(float Fz, in MotoMFLateralParams lat, in MotoMFAligningParams q)
        {
            if (Fz <= 0f || lat.Fz0 <= 0f) return 0f;
            float dfz = (Fz - lat.Fz0) / lat.Fz0;
            return Fz * (q.R0 / lat.Fz0) * (q.qDz1 + q.qDz2 * dfz) * q.lambdaT;
        }

        private static float Equivalent(float a, float ratio, float kappa)
        {
            if (kappa == 0f || ratio == 0f) return a;
            // sgn(α) como en Pacejka: con α = 0 el α equivalente es 0.
            float s = a > 0f ? 1f : a < 0f ? -1f : 0f;
            return MathF.Sqrt(a * a + ratio * ratio * kappa * kappa) * s;
        }
    }
}