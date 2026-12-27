// ============================================================================
//  LongitudinalMFParams.cs
//  Parámetros de la fuerza longitudinal (tracción / frenada) de la
//  Magic Formula, ecuaciones 11.E9–E16 de Pacejka.
//
//  Qué hace:
//    Solo guarda números. No calcula nada. LongitudinalMF.PureFx() los lee.
//    Es un struct para que se copie por valor, no genere basura (GC) y en el
//    futuro pueda ir dentro de un ScriptableObject (por eso [Serializable]).
//
//  Por qué presets estáticos:
//    Unity 6 compila con C# 9, que no permite valores por defecto en los
//    campos de un struct. Así que cada juego de parámetros se crea con una
//    propiedad estática que devuelve un struct ya relleno.
//
//  Fuente de los presets:
//    Sharp, Evangelou y Limebeer (2004), "Advances in the modelling of
//    motorcycle dynamics", Multibody System Dynamics 12, y la tesis de
//    Evangelou (2003). Neumáticos 120/70 ZR17 (delantero) y 180/55 ZR17
//    (trasero). Solo el bloque longitudinal está verificado al 100 %.
// ============================================================================

using System;

namespace ParozuDev.PacejkaPhysics.Core
{
    /// <summary>
    /// Coeficientes de la Magic Formula longitudinal (deslizamiento puro).
    /// Todos adimensionales salvo <see cref="Fz0"/>.
    /// </summary>
    [Serializable]
    public struct LongitudinalMFParams
    {
        // --- Carga de referencia --------------------------------------------
        /// <summary>Carga nominal Fz0 [N]. Los coeficientes se ajustaron alrededor de esta carga.</summary>
        public float Fz0;

        // --- Forma (C) --------------------------------------------------------
        /// <summary>pCx1: factor de forma Cx (11.E11).</summary>
        public float pCx1;

        // --- Pico (D = μ·Fz) --------------------------------------------------
        /// <summary>pDx1: coeficiente de fricción longitudinal μx a carga nominal (11.E13).</summary>
        public float pDx1;
        /// <summary>pDx2: cómo cambia μx con la carga (negativo = más carga, menos μ).</summary>
        public float pDx2;

        // --- Curvatura (E) ----------------------------------------------------
        /// <summary>pEx1: curvatura Ex a carga nominal (11.E14).</summary>
        public float pEx1;
        /// <summary>pEx2: variación lineal de Ex con la carga.</summary>
        public float pEx2;
        /// <summary>pEx3: variación cuadrática de Ex con la carga.</summary>
        public float pEx3;
        /// <summary>pEx4: asimetría tracción/frenada de Ex (depende del signo de κ).</summary>
        public float pEx4;

        // --- Rigidez longitudinal (K = B·C·D) ---------------------------------
        /// <summary>pKx1: rigidez longitudinal por unidad de carga (11.E15).</summary>
        public float pKx1;
        /// <summary>pKx2: variación de la rigidez con la carga.</summary>
        public float pKx2;
        /// <summary>pKx3: variación exponencial de la rigidez con la carga.</summary>
        public float pKx3;

        // --- Factores de ajuste ("mandos" de game feel) -----------------------
        /// <summary>λμx: escala la fricción (1 = asfalto seco; &lt;1 = mojado, tierra...).</summary>
        public float lambdaMuX;
        /// <summary>λKx: escala la rigidez longitudinal (más alto = respuesta más brusca).</summary>
        public float lambdaKx;

        // =====================================================================
        //  Presets
        // =====================================================================

        /// <summary>Neumático delantero 120/70 ZR17 (Sharp, Evangelou y Limebeer, 2004).</summary>
        public static LongitudinalMFParams SharpFront120_70 => new LongitudinalMFParams
        {
            Fz0 = 1100f,
            pCx1 = 1.6064f,
            pDx1 = 1.3806f,
            pDx2 = -0.041429f,
            pEx1 = 0.0263f,
            pEx2 = 0.27056f,
            pEx3 = -0.076882f,
            pEx4 = 1.1268f,
            pKx1 = 25.939f,
            pKx2 = -4.2327f,
            pKx3 = 0.33686f,
            lambdaMuX = 1f,
            lambdaKx = 1f,
        };

        /// <summary>Neumático trasero 180/55 ZR17 (Sharp, Evangelou y Limebeer, 2004).</summary>
        public static LongitudinalMFParams SharpRear180_55 => new LongitudinalMFParams
        {
            Fz0 = 1600f,
            pCx1 = 1.6064f,
            pDx1 = 1.3548f,
            pDx2 = -0.060295f,
            pEx1 = 0.0263f,
            pEx2 = 0.27056f,
            pEx3 = -0.076882f,
            pEx4 = 1.1268f,
            pKx1 = 25.939f,
            pKx2 = -4.2327f,
            pKx3 = 0.33686f,
            lambdaMuX = 1f,
            lambdaKx = 1f,
        };
    }
}