// ============================================================================
//  MotoMFLateralParams.cs  —  Fase 6.1
//  Parámetros de la fuerza lateral pura de la Magic Formula de moto
//  (Pacejka, Tyre and Vehicle Dynamics, §11.6.1, ec. 11.E19–E32).
//
//  Qué hace:
//    Solo guarda números. MotoMFLateral.PureFy() los lee.
//
//  Fuente de los presets:
//    Sharp, Evangelou y Limebeer (2004), "Advances in the modelling of
//    motorcycle dynamics", Multibody System Dynamics 12, 251–283, ec. (7)–(13)
//    y su tabla de parámetros laterales. Ajustes a los datos de De Vries y
//    Pacejka (1998) de un 120/70 ZR17 (delantero) y un 180/55 ZR17 (trasero).
//    Su forma es la de Pacejka 11.E19–E32 sin desplazamientos (SHy = 0,
//    pEy3 = 0) y con:  Cy = pCy1, Cγ = pCy2, Eγ = pEy5.
//    Avisos de los propios autores: μ limitado a 1,3 (pDy1) y, en el 120/70,
//    algunos puntos "inventados" para que el ajuste tuviera sentido: son
//    parámetros de un neumático plausible, no medidas exactas.
//    Ángulos en radianes (como toda la Magic Formula).
// ============================================================================

using System;

namespace ParozuDev.PacejkaPhysics.Core
{
    /// <summary>
    /// Coeficientes de la fuerza lateral pura de la Magic Formula de moto (11.E19–E32).
    /// </summary>
    [Serializable]
    public struct MotoMFLateralParams
    {
        /// <summary>Carga nominal Fz0 [N] (Fz0' = λFz0·Fz0 en Pacejka; aquí λFz0 = 1).</summary>
        public float Fz0;

        // --- Forma ------------------------------------------------------------
        /// <summary>pCy1 = Cy: factor de forma de la parte de deriva (11.E21). Cy + Cγ &lt; 2.</summary>
        public float pCy1;
        /// <summary>pCy2 = Cγ: factor de forma de la parte de camber (11.E29).</summary>
        public float pCy2;

        // --- Pico -------------------------------------------------------------
        /// <summary>pDy1: μy a carga nominal (11.E23).</summary>
        public float pDy1;
        /// <summary>pDy2: variación (exponencial) de μy con la carga.</summary>
        public float pDy2;
        /// <summary>pDy3: caída de μy con el camber, μy / (1 + pDy3·γ²).</summary>
        public float pDy3;

        // --- Curvatura --------------------------------------------------------
        /// <summary>pEy1: curvatura Ey (11.E24).</summary>
        public float pEy1;
        /// <summary>pEy2: variación de Ey con γ².</summary>
        public float pEy2;
        /// <summary>pEy3: asimetría de Ey con el signo de α.</summary>
        public float pEy3;
        /// <summary>pEy4: asimetría de Ey con γ·sgn(α).</summary>
        public float pEy4;
        /// <summary>pEy5 = Eγ: curvatura de la parte de camber (11.E31).</summary>
        public float pEy5;

        // --- Rigideces ---------------------------------------------------------
        /// <summary>pKy1: rigidez de deriva máxima / Fz0 (11.E25).</summary>
        public float pKy1;
        /// <summary>pKy2: forma de la curva rigidez de deriva – carga.</summary>
        public float pKy2;
        /// <summary>pKy3: carga (en Fz0) del máximo de la rigidez de deriva.</summary>
        public float pKy3;
        /// <summary>pKy4: cómo mueve el camber ese máximo (con γ²).</summary>
        public float pKy4;
        /// <summary>pKy5: caída de la rigidez de deriva con γ² (11.E26).</summary>
        public float pKy5;
        /// <summary>pKy6: rigidez de camber / Fz (11.E30).</summary>
        public float pKy6;
        /// <summary>pKy7: variación de la rigidez de camber con la carga.</summary>
        public float pKy7;

        // --- Desplazamiento ---------------------------------------------------
        /// <summary>pHy1: desplazamiento horizontal SHy [rad] (11.E28). 0 en los presets (simétrico).</summary>
        public float pHy1;

        // --- Relajación (carcasa lateral) ----------------------------------------
        /// <summary>
        /// Flexibilidad lateral de la carcasa σα/Kyα = c0 + c1·V + c2·V² [m/N] (Sharp, Evangelou y
        /// Limebeer, 2004, §4.5, ajustada a medidas de De Vries y Pacejka). La rigidez de la carcasa
        /// que usa el transitorio es su inversa, c_y = 1/(c0 + c1·V + c2·V²).
        /// </summary>
        public float relaxC0;
        /// <summary>Término lineal en la velocidad [m/N por m/s].</summary>
        public float relaxC1;
        /// <summary>Término cuadrático en la velocidad [m/N por (m/s)²].</summary>
        public float relaxC2;

        // --- Factores de ajuste (λ de Pacejka 4.E7–E8) --------------------------
        /// <summary>λμy: escala la fricción lateral.</summary>
        public float lambdaMuY;
        /// <summary>λKyα: escala la rigidez de deriva.</summary>
        public float lambdaKyAlpha;
        /// <summary>λKyγ: escala la rigidez de camber.</summary>
        public float lambdaKyGamma;

        // =====================================================================
        //  Presets
        // =====================================================================

        /// <summary>Delantero 120/70 ZR17 (Sharp, Evangelou y Limebeer, 2004).</summary>
        public static MotoMFLateralParams SharpFront120_70 => new MotoMFLateralParams
        {
            Fz0 = 1100f,
            pCy1 = 0.8327f,
            pCy2 = 0.86765f,
            pDy1 = 1.3f, pDy2 = 0f, pDy3 = 0f,
            pEy1 = -1.2556f, pEy2 = -3.2068f, pEy3 = 0f, pEy4 = -3.998f, pEy5 = -15.815f,
            pKy1 = 22.841f, pKy2 = 2.1578f, pKy3 = 2.5058f, pKy4 = -0.08088f, pKy5 = -0.22882f,
            pKy6 = 0.69677f, pKy7 = -0.03077f,
            pHy1 = 0f,
            relaxC0 = 8.633e-6f, relaxC1 = 3.725e-8f, relaxC2 = 8.389e-10f,
            lambdaMuY = 1f, lambdaKyAlpha = 1f, lambdaKyGamma = 1f,
        };

        /// <summary>Trasero 180/55 ZR17 (Sharp, Evangelou y Limebeer, 2004).</summary>
        public static MotoMFLateralParams SharpRear180_55 => new MotoMFLateralParams
        {
            Fz0 = 1600f,
            pCy1 = 0.9f,
            pCy2 = 0.61397f,
            pDy1 = 1.3f, pDy2 = 0f, pDy3 = 0f,
            pEy1 = -2.2227f, pEy2 = -1.669f, pEy3 = 0f, pEy4 = -4.288f, pEy5 = -19.99f,
            pKy1 = 15.791f, pKy2 = 1.6935f, pKy3 = 1.4604f, pKy4 = 0.669f, pKy5 = 0.18708f,
            pKy6 = 0.45512f, pKy7 = 0.013293f,
            pHy1 = 0f,
            relaxC0 = 9.694e-6f, relaxC1 = -1.333e-8f, relaxC2 = 1.898e-9f,
            lambdaMuY = 1f, lambdaKyAlpha = 1f, lambdaKyGamma = 1f,
        };
    }
}