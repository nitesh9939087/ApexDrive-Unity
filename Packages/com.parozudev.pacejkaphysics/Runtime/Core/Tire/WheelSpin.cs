// ============================================================================
//  WheelSpin.cs
//  Velocidad angular de la rueda Ω: cómo acelera o frena la rueda.
//
//  Ecuación (segunda ley de Newton para el giro):
//        I · dΩ/dt = T_motor − Fx·Re − (T_freno + My)·signo(Ω)
//    I       = inercia de la rueda (llanta + neumático + disco) [kg·m²]
//    T_motor = par de tracción que llega a la rueda [N·m] (puede ser negativo: freno motor)
//    Fx·Re   = el suelo empuja la rueda en sentido contrario a la fuerza que transmite
//    T_freno = par de los frenos [N·m], siempre ≥ 0
//    My      = resistencia a la rodadura [N·m], siempre ≥ 0
//
//  El truco del freno:
//    El freno y la rodadura SIEMPRE se oponen al giro, pero nunca pueden
//    hacer que la rueda gire al revés. Si en un paso el freno quitaría más
//    velocidad de la que hay, la rueda se queda en Ω = 0 (bloqueada).
//    Sin este truco, una rueda frenada parada vibraría entre +Ω y −Ω.
//
//  Por qué la rueda no es un Rigidbody:
//    Su giro es muy rápido y "rígido" numéricamente: con el paso de física de
//    Unity explotaría. Lo integramos nosotros con subpasos de ~1 ms.
// ============================================================================

namespace ParozuDev.PacejkaPhysics.Core
{
    /// <summary>
    /// Integración de la velocidad angular de la rueda.
    /// </summary>
    public static class WheelSpin
    {
        /// <summary>
        /// Avanza Ω un paso de tiempo (Euler semi-implícito con freno que no invierte el giro).
        /// </summary>
        /// <param name="omega">Velocidad angular actual [rad/s]. Positiva = rodando hacia delante.</param>
        /// <param name="inertia">Inercia de la rueda alrededor de su eje [kg·m²].</param>
        /// <param name="driveTorque">Par motor en la rueda [N·m].</param>
        /// <param name="resistiveTorque">Par que se opone al giro (freno + rodadura) [N·m], ≥ 0.</param>
        /// <param name="Fx">Fuerza longitudinal del suelo sobre el neumático [N].</param>
        /// <param name="Re">Radio efectivo de rodadura [m].</param>
        /// <param name="h">Paso de tiempo [s].</param>
        /// <param name="stopped">true si el freno/rodadura han dejado la rueda en Ω = 0.</param>
        /// <returns>Velocidad angular nueva [rad/s].</returns>
        public static float Step(float omega, float inertia, float driveTorque, float resistiveTorque,
                                 float Fx, float Re, float h, out bool stopped)
        {
            stopped = false;
            if (inertia <= 0f)
                return omega;

            if (resistiveTorque < 0f)
                resistiveTorque = -resistiveTorque;

            // 1) Lo que haría la rueda solo con el motor y el suelo.
            float free = omega + h * (driveTorque - Fx * Re) / inertia;

            // 2) Cuánta velocidad puede quitar el freno (+ rodadura) en este paso.
            float maxReduction = h * resistiveTorque / inertia;

            // 3) Si puede quitarla toda, la rueda se para (no se invierte).
            if (free <= maxReduction && free >= -maxReduction)
            {
                stopped = true;
                return 0f;
            }

            // 4) Si no, la reduce en sentido contrario al giro.
            return free > 0f ? free - maxReduction : free + maxReduction;
        }
    }
}