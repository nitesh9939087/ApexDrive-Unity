// ============================================================================
//  SimplifiedMotoTireParams.cs
//  Parámetros del modelo de neumático de moto simplificado de Pacejka.
//  Tyre and Vehicle Dynamics, §11.2.4 (ec. 11.32–11.60) y Tabla 11.1 (pág. 531).
//
//  Qué hace:
//    Solo guarda números, igual que LongitudinalMFParams. Los lee
//    SimplifiedMotoTire.Evaluate().
//
//  Por qué este modelo primero:
//    Tiene pocos parámetros (d1–d8, e1–e10, f1–f2) y el libro da una tabla
//    COMPLETA para un neumático delantero y otro trasero. Es un neumático
//    "hipotético" (no medido en un banco), pero coherente: sus curvas son las
//    de las Fig. 11.5 y 11.6 del libro.
//
//  Signos:
//    Pacejka usa aquí una convención SAE adaptada (y a la derecha). Como el
//    modelo es simétrico (cambiar el signo de α y γ a la vez cambia el signo
//    de Fy, Mz y Mx), los mismos coeficientes valen tal cual en nuestra
//    convención ISO (y a la izquierda). Ver Documentation~/Convenciones.md.
// ============================================================================

using System;

namespace ParozuDev.PacejkaPhysics.Core
{
    /// <summary>
    /// Coeficientes del modelo lateral de moto simplificado (Pacejka, Tabla 11.1).
    /// </summary>
    [Serializable]
    public struct SimplifiedMotoTireParams
    {
        // --- Carga de referencia --------------------------------------------
        /// <summary>Fzo: carga nominal [N] (en el libro, la carga estática de esa rueda).</summary>
        public float Fz0;

        // --- Rigideces (pendientes en el origen) ------------------------------
        /// <summary>d1: rigidez de deriva por unidad de carga nominal. CFαo = d1·Fzo + d2·(Fz − Fzo) (11.33).</summary>
        public float d1;
        /// <summary>d2: cómo crece la rigidez de deriva al aumentar la carga.</summary>
        public float d2;
        /// <summary>d3: rigidez de camber por unidad de carga. CFγ = d3·Fz (11.34). Equivale a kφ de Cossalter.</summary>
        public float d3;

        // --- Pico y forma de Fy -----------------------------------------------
        /// <summary>d4: coeficiente de fricción lateral μ (pico D0 = d4·Fz) (11.42).</summary>
        public float d4;
        /// <summary>d5: pérdida de rigidez de deriva con el camber: CFα = CFαo/(1 + d5·γ²) (11.32).</summary>
        public float d5;
        /// <summary>d6: desplazamiento vertical de Fy por camber (11.46).</summary>
        public float d6;
        /// <summary>d7: pérdida de fricción con el camber: D0 = d4·Fz/(1 + d7·γ²) (11.42).</summary>
        public float d7;
        /// <summary>d8: factor de forma C de Fy (11.40).</summary>
        public float d8;

        // --- Momento autoalineante Mz y vuelco Mx -----------------------------
        /// <summary>e1: CMα = e1·Fz. Define la estela neumática tαo = CMα/CFαo (11.35, 11.38).</summary>
        public float e1;
        /// <summary>e2: par de camber C'Mγ = e2·Fz (11.36). Es el "twisting torque" de Cossalter.</summary>
        public float e2;
        /// <summary>e3: radio de corona rc [m] (radio de la sección transversal del neumático) (11.37).</summary>
        public float e3;
        /// <summary>e4: cómo afecta el camber al factor Br del par residual (11.54).</summary>
        public float e4;
        /// <summary>e5: cómo afecta el camber a la estela y a Cr (11.55–11.56).</summary>
        public float e5;
        /// <summary>e6: saturación del par de camber: Mzro = C'Mγ·atan(e6·γ)/e6 (11.57).</summary>
        public float e6;
        /// <summary>e7: Bt, rapidez con que la estela cae al aumentar la deriva (11.52).</summary>
        public float e7;
        /// <summary>e8: Ct, forma de la caída de la estela (11.53).</summary>
        public float e8;
        /// <summary>e9: Br del par residual (11.54).</summary>
        public float e9;
        /// <summary>e10: Cr del par residual (11.55).</summary>
        public float e10;

        // --- Longitud de relajación (se usará en la Fase 2) -------------------
        /// <summary>f1: σ = f1·Fzo + f2·(Fz − Fzo) [m/N] (11.39).</summary>
        public float f1;
        /// <summary>f2: variación de σ con la carga [m/N].</summary>
        public float f2;

        // =====================================================================
        //  Presets (Pacejka, Tabla 11.1)
        // =====================================================================

        /// <summary>Neumático delantero hipotético de la Tabla 11.1 (Fzo = 1732 N, Fig. 11.5).</summary>
        public static SimplifiedMotoTireParams PacejkaFront => new SimplifiedMotoTireParams
        {
            Fz0 = 1732f,
            d1 = 14f, d2 = 9f, d3 = 0.8f, d4 = 1.2f, d5 = 0.15f, d6 = 0.1f, d7 = 0.15f, d8 = 1.6f,
            e1 = 0.4f, e2 = 0.04f, e3 = 0.08f,
            e4 = 10f, e5 = 2f, e6 = 1.5f, e7 = 50f, e8 = 1.1f, e9 = 20f, e10 = 1f,
            f1 = 0.00015f, f2 = 0.0001f,
        };

        /// <summary>Neumático trasero hipotético de la Tabla 11.1 (Fzo = 2094 N, Fig. 11.5).</summary>
        public static SimplifiedMotoTireParams PacejkaRear => new SimplifiedMotoTireParams
        {
            Fz0 = 2094f,
            d1 = 13f, d2 = 4f, d3 = 0.8f, d4 = 1.2f, d5 = 0.4f, d6 = 0.1f, d7 = 0.15f, d8 = 1.6f,
            e1 = 0.4f, e2 = 0.07f, e3 = 0.10f,
            e4 = 10f, e5 = 2f, e6 = 1.5f, e7 = 50f, e8 = 1.1f, e9 = 20f, e10 = 1f,
            f1 = 0.00015f, f2 = 0.0001f,
        };
    }
}