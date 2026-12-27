// ============================================================================
//  Drivetrain.cs
//  Motor, embrague, cambio y transmisión final por cadena.
//
//  Fuentes:
//    - Cossalter §3.4 (Ejemplo 6): relaciones de velocidad y masa equivalente
//      m* = m + Σ I·τ²; el motor pesa mucho aunque su inercia sea pequeña porque
//      gira muy deprisa respecto a la rueda.
//    - Cossalter §6.1 (Fig. 6-4, 6-5): geometría de la cadena, punto A, ángulo
//      de squat σ y relación de squat ℜ = tan τ / tan σ.
//
//  Convención de relaciones: relación = ω de entrada / ω de salida
//  (como Cossalter: motor→primario 2, piñón→corona 2,6...).
//  "Relación total" = vueltas del cigüeñal por cada vuelta de la rueda.
//
//  Modelo de embrague (automático, sencillo):
//    - Bloqueado: el motor va unido a la rueda; su inercia se suma a la de la
//      rueda multiplicada por la relación al cuadrado (masa equivalente).
//    - Patinando (al salir desde parado): el motor se queda en unas
//      revoluciones de salida y pasa a la rueda el par que da a esas vueltas.
//    - Abierto: en punto muerto, o casi parado sin gas (no se cala al frenar).
// ============================================================================

using System;

namespace ParozuDev.PacejkaPhysics.Core
{
    /// <summary>Curva de par del motor y su inercia.</summary>
    [Serializable]
    public struct EngineParams
    {
        /// <summary>Revoluciones de ralentí [rpm].</summary>
        public float idleRpm;
        /// <summary>Corte de inyección [rpm]: por encima no da par.</summary>
        public float limiterRpm;
        /// <summary>Inercia del cigüeñal y lo que gira con él [kg·m²]. Cossalter Ej. 6: 0,05.</summary>
        public float inertia;
        /// <summary>Revoluciones de la curva de par a plena carga [rpm] (en orden creciente).</summary>
        public float[] curveRpm;
        /// <summary>Par a plena carga en el cigüeñal [N·m] para cada punto de curveRpm.</summary>
        public float[] curveTorque;
        /// <summary>Freno motor sin gas: par = −(frictionBase + frictionPerRpm·rpm) [N·m].</summary>
        public float frictionBase;
        /// <summary>Parte del freno motor que crece con las revoluciones [N·m/rpm].</summary>
        public float frictionPerRpm;

        /// <summary>
        /// Tetracilíndrica deportiva de 600 cm³ (valores típicos): 66 N·m a 11 000 rpm,
        /// ≈ 88 kW a 13 500 rpm, corte a 15 000 rpm.
        /// </summary>
        public static EngineParams Sport600 => new EngineParams
        {
            idleRpm = 1500f,
            limiterRpm = 15000f,
            inertia = 0.05f,
            curveRpm = new[] { 1000f, 3000f, 5000f, 8000f, 11000f, 13500f, 15000f },
            curveTorque = new[] { 28f, 40f, 48f, 58f, 66f, 62f, 52f },
            frictionBase = 4f,
            frictionPerRpm = 0.0015f,
        };
    }

    /// <summary>Embrague, cambio y transmisión final.</summary>
    [Serializable]
    public struct GearboxParams
    {
        /// <summary>Relación primaria cigüeñal→embrague. Cossalter Ej. 6: 2.</summary>
        public float primaryRatio;
        /// <summary>Relaciones de cada marcha (1ª, 2ª...).</summary>
        public float[] gears;
        /// <summary>Dientes del piñón de salida.</summary>
        public int frontSprocketTeeth;
        /// <summary>Dientes de la corona.</summary>
        public int rearSprocketTeeth;
        /// <summary>Paso de la cadena [m] (5/8" = 0,015875 m, cadenas 520/525/530).</summary>
        public float chainPitch;
        /// <summary>Rendimiento de toda la transmisión (0–1).</summary>
        public float efficiency;
        /// <summary>Revoluciones a las que el embrague termina de cerrar al salir [rpm].</summary>
        public float launchRpm;
        /// <summary>Tiempo sin par al cambiar de marcha [s].</summary>
        public float shiftTime;
        /// <summary>Inercia del eje primario [kg·m²] (Cossalter Ej. 6: 0,005).</summary>
        public float primaryShaftInertia;
        /// <summary>Inercia del eje secundario [kg·m²] (Cossalter Ej. 6: 0,007).</summary>
        public float secondaryShaftInertia;

        /// <summary>Cambio de 6 marchas típico de una 600 deportiva, cadena 15/43.</summary>
        public static GearboxParams Sport600 => new GearboxParams
        {
            primaryRatio = 2.0f,
            gears = new[] { 2.65f, 1.94f, 1.60f, 1.38f, 1.23f, 1.11f },
            frontSprocketTeeth = 15,
            rearSprocketTeeth = 43,
            chainPitch = 0.015875f,
            efficiency = 0.92f,
            launchRpm = 5000f,
            shiftTime = 0.08f,
            primaryShaftInertia = 0.005f,
            secondaryShaftInertia = 0.007f,
        };

        /// <summary>Número de marchas.</summary>
        public int GearCount => gears != null ? gears.Length : 0;
    }

    /// <summary>Estado del embrague.</summary>
    public enum ClutchState
    {
        /// <summary>Motor separado de la rueda (punto muerto o casi parado sin gas).</summary>
        Open,
        /// <summary>Patinando: saliendo desde parado.</summary>
        Slipping,
        /// <summary>Motor unido a la rueda.</summary>
        Locked,
    }

    /// <summary>Estado del motor y del cambio.</summary>
    public struct DrivetrainState
    {
        /// <summary>Marcha (0 = punto muerto).</summary>
        public int gear;
        /// <summary>Revoluciones del motor [rpm].</summary>
        public float engineRpm;
        /// <summary>Tiempo que queda de corte por cambio [s].</summary>
        public float shiftTimer;
        /// <summary>Estado del embrague.</summary>
        public ClutchState clutch;
    }

    /// <summary>Lo que la transmisión le da a la rueda trasera en un paso.</summary>
    public struct DrivetrainOutput
    {
        /// <summary>Par en la rueda [N·m] (+ empuja hacia delante, − freno motor).</summary>
        public float wheelTorque;
        /// <summary>Par del motor en el cigüeñal [N·m].</summary>
        public float engineTorque;
        /// <summary>Inercia extra que nota el giro de la rueda: Σ I·r² [kg·m²].</summary>
        public float reflectedInertia;
        /// <summary>Inercia extra para el momento angular (reacción y giroscópico): Σ ±I·r [kg·m²].</summary>
        public float momentumInertia;
        /// <summary>Tensión de la cadena [N] (≥ 0).</summary>
        public float chainTension;
        /// <summary>true si tira el ramal superior (motor empujando); false si el inferior (freno motor).</summary>
        public bool upperRun;
    }

    /// <summary>Funciones del motor.</summary>
    public static class Engine
    {
        /// <summary>Par a plena carga [N·m] (interpolación lineal de la curva).</summary>
        public static float FullThrottleTorque(float rpm, in EngineParams p)
        {
            float[] x = p.curveRpm, y = p.curveTorque;
            if (x == null || y == null || x.Length == 0 || x.Length != y.Length) return 0f;
            if (rpm <= x[0]) return y[0];
            int n = x.Length;
            if (rpm >= x[n - 1]) return y[n - 1];
            for (int i = 1; i < n; i++)
            {
                if (rpm <= x[i])
                {
                    float t = (rpm - x[i - 1]) / (x[i] - x[i - 1]);
                    return y[i - 1] + t * (y[i] - y[i - 1]);
                }
            }
            return y[n - 1];
        }

        /// <summary>Freno motor (positivo) [N·m].</summary>
        public static float Friction(float rpm, in EngineParams p)
        {
            return p.frictionBase + p.frictionPerRpm * MathF.Max(rpm, 0f);
        }

        /// <summary>
        /// Par neto del motor [N·m]: gas·plena carga − (1 − gas)·freno motor. Con el corte no da par positivo.
        /// </summary>
        public static float Torque(float rpm, float throttle, in EngineParams p)
        {
            float g = Math.Clamp(throttle, 0f, 1f);
            float t = g * FullThrottleTorque(rpm, p) - (1f - g) * Friction(rpm, p);
            if (rpm >= p.limiterRpm && t > 0f) t = 0f;
            return t;
        }

        /// <summary>Potencia [W] para un par [N·m] y unas revoluciones [rpm].</summary>
        public static float Power(float torque, float rpm) => torque * rpm * (2f * MathF.PI / 60f);
    }

    /// <summary>Relaciones, masa equivalente, cadena y squat.</summary>
    public static class Transmission
    {
        /// <summary>rad/s → rpm.</summary>
        public const float RadPerSecToRpm = 60f / (2f * MathF.PI);

        /// <summary>Radio primitivo de un piñón o corona [m]: r = paso / (2·sin(π/z)).</summary>
        public static float SprocketRadius(int teeth, float pitch)
        {
            return pitch / (2f * MathF.Sin(MathF.PI / Math.Max(teeth, 3)));
        }

        /// <summary>Relación final corona/piñón.</summary>
        public static float FinalRatio(in GearboxParams g)
        {
            return (float)g.rearSprocketTeeth / Math.Max(g.frontSprocketTeeth, 1);
        }

        /// <summary>Vueltas del cigüeñal por vuelta de rueda en una marcha (1..n). 0 en punto muerto.</summary>
        public static float TotalRatio(in GearboxParams g, int gear)
        {
            if (gear < 1 || gear > g.GearCount) return 0f;
            return g.primaryRatio * g.gears[gear - 1] * FinalRatio(g);
        }

        /// <summary>
        /// Inercias de motor y ejes vistas desde la rueda (marcha engranada):
        /// reflected = Σ I·r² (para el giro de la rueda) y momentum = Σ ±I·r (para la reacción y el
        /// giroscópico). El primario gira al revés que el cigüeñal; el secundario, igual que la rueda.
        /// </summary>
        public static void ReflectedInertia(in EngineParams e, in GearboxParams g, int gear, bool crankRotatesBackward,
                                            out float reflected, out float momentum)
        {
            reflected = 0f; momentum = 0f;
            if (gear < 1 || gear > g.GearCount) return;
            float rs = FinalRatio(g);                 // secundario / rueda
            float rp = g.gears[gear - 1] * rs;        // primario / rueda
            float rm = g.primaryRatio * rp;           // cigüeñal / rueda
            reflected = e.inertia * rm * rm + g.primaryShaftInertia * rp * rp + g.secondaryShaftInertia * rs * rs;
            float crankSign = crankRotatesBackward ? -1f : 1f;
            // Cada engranaje invierte el giro: cigüeñal(±) → primario (contrario) → secundario (como la rueda).
            momentum = crankSign * e.inertia * rm - crankSign * g.primaryShaftInertia * rp + g.secondaryShaftInertia * rs;
        }

        /// <summary>
        /// Masa equivalente de Cossalter (Ej. 6): m* = m + Iwr·τr² + Iwf·τf² + Im·τm² + Ip·τp² + Is·τs²,
        /// con τ = velocidad angular de cada pieza / velocidad de la moto [rad/m].
        /// </summary>
        public static float EquivalentMass(float mass, float frontRadius, float rearRadius,
                                           float frontWheelInertia, float rearWheelInertia,
                                           float engineInertia, float primaryInertia, float secondaryInertia,
                                           float engineToPrimary, float primaryToSecondary, float secondaryToWheel)
        {
            float tr = 1f / rearRadius, tf = 1f / frontRadius;
            float ts = secondaryToWheel * tr;
            float tp = primaryToSecondary * ts;
            float tm = engineToPrimary * tp;
            return mass + rearWheelInertia * tr * tr + frontWheelInertia * tf * tf
                 + engineInertia * tm * tm + primaryInertia * tp * tp + secondaryInertia * ts * ts;
        }

        /// <summary>
        /// Dirección de un ramal de la cadena en la vista lateral (z adelante, y arriba), de la corona
        /// hacia el piñón, y el punto donde sale de la corona. upper = ramal superior.
        /// </summary>
        public static void ChainRun(float wheelZ, float wheelY, float sprocketZ, float sprocketY,
                                    float rearRadius, float frontRadius, bool upper,
                                    out float dirZ, out float dirY, out float startZ, out float startY)
        {
            float dz = sprocketZ - wheelZ, dy = sprocketY - wheelY;
            float d = MathF.Max(MathF.Sqrt(dz * dz + dy * dy), 1e-4f);
            float phi = MathF.Atan2(dy, dz);
            float tilt = MathF.Asin(Math.Clamp((rearRadius - frontRadius) / d, -1f, 1f));
            // Ramal superior: tangente por arriba (baja hacia el piñón si la corona es mayor).
            float g = upper ? phi - tilt : phi + tilt;
            dirZ = MathF.Cos(g); dirY = MathF.Sin(g);
            float nz = -MathF.Sin(g), ny = MathF.Cos(g);       // normal hacia arriba del ramal
            float side = upper ? 1f : -1f;
            startZ = wheelZ + side * rearRadius * nz;
            startY = wheelY + side * rearRadius * ny;
        }

        /// <summary>
        /// Relación de squat de Cossalter (§6.1.3): ℜ = tan τ / tan σ, con tan τ = h/p (recta de
        /// transferencia de carga) y σ el ángulo de la recta contacto trasero → A, siendo A el corte
        /// del ramal superior de la cadena con la recta centro de rueda–pivote.
        /// ℜ = 1: el empuje no mueve la suspensión trasera; ℜ &gt; 1: la comprime; ℜ &lt; 1: la extiende.
        /// Coordenadas laterales (z adelante, y arriba) con el suelo en y = contactY.
        /// </summary>
        public static float SquatRatio(float cogHeight, float wheelbase, float contactY,
                                       float wheelZ, float wheelY, float pivotZ, float pivotY,
                                       float sprocketZ, float sprocketY, float rearRadius, float frontRadius)
        {
            ChainRun(wheelZ, wheelY, sprocketZ, sprocketY, rearRadius, frontRadius, true,
                     out float ez, out float ey, out float sz, out float sy);
            // Corte de (s + t·e) con (W + u·(P − W)).
            float az = pivotZ - wheelZ, ay = pivotY - wheelY;
            float det = ez * (-ay) - ey * (-az);
            if (MathF.Abs(det) < 1e-9f) return float.PositiveInfinity;
            float rz = wheelZ - sz, ry = wheelY - sy;
            float t = (rz * (-ay) - ry * (-az)) / det;
            float Az = sz + t * ez, Ay = sy + t * ey;
            float tanSigma = (Ay - contactY) / (Az - wheelZ);
            float tanTau = cogHeight / wheelbase;
            return tanTau / tanSigma;
        }

        /// <summary>
        /// Cambio de cabeceo con un empuje (Cossalter §6.1.4, Ejemplo 2) [rad, morro arriba +]:
        /// Δμ = (ΔN/kf − ΔN·(1/ℜ − 1)/kr) / p. ΔN = transferencia de carga [N]; kf, kr rigideces reducidas.
        /// </summary>
        public static float SquatPitchChange(float loadTransfer, float frontStiffness, float rearStiffness,
                                             float squatRatio, float wheelbase)
        {
            float front = loadTransfer / frontStiffness;                                // sube el morro
            float rearExtension = loadTransfer * (1f / squatRatio - 1f) / rearStiffness; // sube la cola si ℜ < 1
            return (front - rearExtension) / wheelbase;
        }
    }

    /// <summary>Paso del motor, embrague y cambio.</summary>
    public static class Drivetrain
    {
        /// <summary>
        /// Avanza la transmisión un paso. Calcula el par en la rueda trasera según el gas, la marcha y
        /// la velocidad de giro de la rueda.
        /// </summary>
        /// <param name="st">Estado (se actualiza).</param>
        /// <param name="throttle">Gas 0–1.</param>
        /// <param name="wheelOmega">Velocidad angular de la rueda trasera [rad/s].</param>
        /// <param name="automatic">Cambio automático.</param>
        /// <param name="upshiftRpm">Sube de marcha por encima de estas vueltas.</param>
        /// <param name="downshiftRpm">Baja de marcha por debajo de estas vueltas.</param>
        /// <param name="crankRotatesBackward">Cigüeñal girando al revés que las ruedas.</param>
        /// <param name="dt">Paso [s].</param>
        public static DrivetrainOutput Step(ref DrivetrainState st, in EngineParams e, in GearboxParams g,
                                            float throttle, float wheelOmega, bool automatic,
                                            float upshiftRpm, float downshiftRpm, bool crankRotatesBackward, float dt)
        {
            var o = new DrivetrainOutput();
            throttle = Math.Clamp(throttle, 0f, 1f);
            if (st.shiftTimer > 0f) st.shiftTimer = MathF.Max(0f, st.shiftTimer - dt);

            // --- Cambio automático ---
            if (automatic && g.GearCount > 0)
            {
                if (st.gear == 0) st.gear = 1;
                float rpmNow = MathF.Abs(wheelOmega) * Transmission.TotalRatio(g, st.gear) * Transmission.RadPerSecToRpm;
                if (st.clutch == ClutchState.Locked && st.shiftTimer <= 0f)
                {
                    if (rpmNow > upshiftRpm && st.gear < g.GearCount)
                    {
                        st.gear++;
                        st.shiftTimer = g.shiftTime;
                    }
                    else if (rpmNow < downshiftRpm && st.gear > 1)
                    {
                        float lower = MathF.Abs(wheelOmega) * Transmission.TotalRatio(g, st.gear - 1) * Transmission.RadPerSecToRpm;
                        if (lower < upshiftRpm)
                        {
                            st.gear--;
                            st.shiftTimer = g.shiftTime;
                        }
                    }
                }
                // Casi parada: primera.
                if (MathF.Abs(wheelOmega) * Transmission.TotalRatio(g, 1) * Transmission.RadPerSecToRpm < 0.6f * g.launchRpm) st.gear = 1;
            }

            float ratio = Transmission.TotalRatio(g, st.gear);
            if (ratio <= 0f)
            {
                // Punto muerto: el motor va a lo suyo.
                st.clutch = ClutchState.Open;
                st.engineRpm = e.idleRpm + throttle * (e.limiterRpm - e.idleRpm) * 0.5f;
                return o;
            }

            float coupledRpm = wheelOmega * ratio * Transmission.RadPerSecToRpm;
            float launchTarget = e.idleRpm + throttle * (g.launchRpm - e.idleRpm);

            // --- Embrague ---
            if (coupledRpm >= launchTarget && coupledRpm >= e.idleRpm * 1.05f)
                st.clutch = ClutchState.Locked;
            else if (throttle > 0.02f)
                st.clutch = ClutchState.Slipping;
            else
                st.clutch = ClutchState.Open;

            float engineTorque;
            switch (st.clutch)
            {
                case ClutchState.Locked:
                    st.engineRpm = coupledRpm;
                    engineTorque = Engine.Torque(coupledRpm, throttle, e);
                    Transmission.ReflectedInertia(e, g, st.gear, crankRotatesBackward,
                                                  out o.reflectedInertia, out o.momentumInertia);
                    break;
                case ClutchState.Slipping:
                    // El motor se sostiene en las vueltas de salida; el embrague pasa su par.
                    st.engineRpm = MathF.Max(launchTarget, coupledRpm);
                    engineTorque = MathF.Max(0f, Engine.Torque(st.engineRpm, throttle, e));
                    break;
                default:
                    st.engineRpm = e.idleRpm;
                    engineTorque = 0f;
                    break;
            }

            if (st.shiftTimer > 0f && engineTorque > 0f) engineTorque = 0f;     // corte al cambiar

            o.engineTorque = engineTorque;
            o.wheelTorque = engineTorque * ratio * (engineTorque >= 0f ? g.efficiency : 1f / g.efficiency);
            float rr = Transmission.SprocketRadius(g.rearSprocketTeeth, g.chainPitch);
            o.chainTension = MathF.Abs(o.wheelTorque) / rr;
            o.upperRun = o.wheelTorque >= 0f;
            return o;
        }
    }
}