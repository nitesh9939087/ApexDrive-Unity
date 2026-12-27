// ============================================================================
//  RollingResistance.cs
//  Resistencia a la rodadura del neumático.
//  Cossalter, Motorcycle Dynamics, §2.3 (Fig. 2-5 y 2-6).
//
//  Qué es:
//    Al rodar, la goma se deforma y no devuelve toda la energía (histéresis).
//    La presión en la huella se desplaza hacia delante una distancia d, y eso
//    crea un par que frena la rueda:
//        My = d · Fz            (momento de resistencia a la rodadura)
//        Fw = fw · Fz = (d/R)·Fz (fuerza equivalente en el suelo)
//    fw es el "coeficiente de resistencia a la rodadura" (~0,02 típico).
//
//  Cómo se usará (Fase 2):
//    My NO se aplica como fuerza al chasis. Entra en la ecuación de giro de la
//    rueda (I·dΩ/dt = T_motor − T_freno − Fx·R − My) y el chasis lo nota a
//    través de Fx. Por eso aquí solo devolvemos magnitudes positivas: quien lo
//    use pone el signo contrario al giro de la rueda.
//
//  Por qué no la ecuación 11.E70 de Pacejka:
//    Necesita los parámetros qsy1 y qsy2, que no tenemos para un neumático de
//    moto. La fórmula empírica de Cooper (en Cossalter) solo pide presión y
//    velocidad, que son además dos "mandos" interesantes para el juego.
// ============================================================================

namespace ParozuDev.PacejkaPhysics.Core
{
    /// <summary>
    /// Resistencia a la rodadura (Cossalter §2.3).
    /// </summary>
    public static class RollingResistance
    {
        /// <summary>Velocidad [km/h] a la que cambia la fórmula de Cooper.</summary>
        public const float CooperSpeedLimitKmh = 165f;

        /// <summary>Presión mínima admitida [bar], para no dividir entre cero.</summary>
        private const float MinPressureBar = 0.1f;

        /// <summary>
        /// Coeficiente de resistencia a la rodadura fw según la fórmula empírica de
        /// Kevin Cooper (citada por Cossalter, §2.3).
        /// </summary>
        /// <param name="speedKmh">Velocidad de avance [km/h] (se usa su valor absoluto).</param>
        /// <param name="pressureBar">Presión de inflado [bar].</param>
        /// <returns>fw (adimensional). Típico: 0,015–0,03 a velocidad normal.</returns>
        /// <remarks>
        /// La fórmula tiene un salto en 165 km/h (pasa de ~0,036 a ~0,043 con 2,25 bar).
        /// Es así en el libro; a esa velocidad la resistencia aerodinámica es muchísimo
        /// mayor, así que en la práctica no se nota.
        /// </remarks>
        public static float CooperCoefficient(float speedKmh, float pressureBar)
        {
            float v = speedKmh < 0f ? -speedKmh : speedKmh;
            float p = pressureBar < MinPressureBar ? MinPressureBar : pressureBar;

            if (v < CooperSpeedLimitKmh)
                return 0.0085f + 0.018f / p + 1.59e-6f * v * v / p;   // V < 165 km/h

            return 0.018f / p + 2.91e-6f * v * v / p;                  // V ≥ 165 km/h
        }

        /// <summary>
        /// Fuerza de resistencia a la rodadura Fw = fw · Fz [N]. Siempre ≥ 0.
        /// </summary>
        public static float Force(float fw, float Fz)
        {
            if (Fz <= 0f) return 0f;
            return fw * Fz;
        }

        /// <summary>
        /// Momento de resistencia a la rodadura My = fw · Fz · R [N·m]. Siempre ≥ 0.
        /// El signo (contrario al giro de la rueda) lo pone quien lo use.
        /// </summary>
        /// <param name="fw">Coeficiente de resistencia a la rodadura.</param>
        /// <param name="Fz">Carga vertical [N].</param>
        /// <param name="radius">Radio de rodadura de la rueda [m].</param>
        public static float Moment(float fw, float Fz, float radius)
        {
            return Force(fw, Fz) * radius;
        }
    }
}