// ============================================================================
//  TransientSlip.cs
//  Relajación del neumático: la fuerza NO aparece de golpe, sino después de
//  que la rueda ruede unos centímetros (la "longitud de relajación" σ).
//
//  Fuentes:
//    - Pacejka, ec. 11.27–11.28 y cap. 7 (§7.2.3, modelo "fully non-linear":
//      la relajación se acorta cuando el neumático satura).
//    - Cossalter §2.5.7: muelle + amortiguador en serie, L = Kλ/ks.
//    - G. Rill, modelo TMeasy ("First order tire dynamics", 2006): misma
//      idea, escrita de forma que no divide por la velocidad.
//
//  La idea física:
//    La carcasa es un MUELLE de rigidez c entre la llanta y la huella.
//    La fuerza que llega a la moto es la del muelle: F = c·u (+ amortiguador),
//    donde u es la deformación física de la carcasa (unos milímetros).
//    La huella, por su lado, "quiere" dar la fuerza de la curva de Pacejka
//    F_ss(s) para el deslizamiento actual s. El muelle se va estirando o
//    encogiendo hasta que las dos fuerzas coinciden.
//
//  Ecuación (Rill): con G = F_ss(s)/s (rigidez secante) y V* = |Vcx| + ε:
//        du/dt = −(G·Vs + c·V*·u) / (G + d·V*)
//    - En régimen estacionario: c·u = G·s = F_ss(s). Da la fuerza de Pacejka.
//    - Con deslizamiento pequeño (G = K0) es la relajación clásica con
//      σ = K0/c (Cossalter: L = Kλ/ks).
//    - Si el neumático satura, G baja y la relajación se acorta (Pacejka §7.2.3).
//    - Parado (V* → 0): du/dt = −Vs. El neumático es un muelle: una moto
//      aparcada en una cuesta no resbala.
//    - Al descargarse, la fuerza baja en línea recta con u (es un muelle), sin
//      volver a pasar por el pico de la curva. Esto evita "rebotes".
//
//  Integración: Euler implícito (la ecuación es lineal en u), estable con
//  cualquier paso de tiempo.
//
//  Baja velocidad (StepStick):
//    Con la moto parada el deslizamiento s = −Vs/V* no tiene sentido (V* ≈ 0):
//    cualquier giro de la rueda parecería un derrape enorme. Por debajo del
//    umbral de baja velocidad se mezcla el modelo de Rill con uno "pegado":
//    la huella no se mueve, la carcasa es un muelle y solo resbala si su fuerza
//    supera el agarre máximo (rozamiento estático). Así la moto puede arrancar
//    sin patinar y quedarse quieta en una cuesta.
// ============================================================================

using System;

namespace ParozuDev.PacejkaPhysics.Core
{
    /// <summary>
    /// Parámetros del comportamiento transitorio y a baja velocidad.
    /// No vienen del libro: son valores físicamente razonables para ajustar en juego.
    /// </summary>
    [Serializable]
    public struct TransientParams
    {
        /// <summary>
        /// Rigidez longitudinal de la carcasa c_x [N/m]. Define σκ = Kx / c_x.
        /// Típico: 150–300 kN/m. (La lateral sale de Pacejka 11.39: c_y = CFα / σα.)
        /// </summary>
        public float longitudinalCarcassStiffness;

        /// <summary>
        /// Por debajo de esta velocidad [m/s] se mezcla el modelo "pegado" (huella quieta)
        /// y se añade amortiguamiento a la carcasa. Típico: 2–5 m/s.
        /// </summary>
        public float lowSpeedThreshold;

        /// <summary>Amortiguamiento longitudinal de la carcasa a velocidad cero [N·s/m].</summary>
        public float lowSpeedDampingLongitudinal;

        /// <summary>Amortiguamiento lateral de la carcasa a velocidad cero [N·s/m].</summary>
        public float lowSpeedDampingLateral;

        /// <summary>
        /// Amortiguamiento longitudinal propio de la carcasa a cualquier velocidad [N·s/m]
        /// (el "d" de TMeasy, en paralelo con el muelle). Por debajo del umbral manda el mayor
        /// de este y el de baja velocidad.
        /// </summary>
        public float carcassDampingLongitudinal;

        /// <summary>
        /// Amortiguamiento lateral propio de la carcasa [N·s/m] (Fase 5.1). Hace falta entre el
        /// umbral de baja velocidad y unos 8 m/s: ahí la carcasa (muelle c_y) y la poca masa que
        /// "nota" el contacto (12–20 kg en la moto) forman un modo de unos 12 Hz que la deriva
        /// (CFα/V, casi rígida a poca velocidad) no amortigua, y el acoplamiento explícito con el
        /// Rigidbody lo vuelve inestable. Valor elegido para amortiguar ese modo, no sacado de
        /// los libros. Se limita con la masa efectiva igual que el de baja velocidad.
        /// </summary>
        public float carcassDampingLateral;

        /// <summary>
        /// Velocidad [m/s] a la que el amortiguamiento propio de la carcasa ha bajado a 0 (en línea
        /// recta desde parado). Así no cambia la relajación a velocidad de marcha, donde
        /// la longitud de relajación efectiva sería σ + d·V/c.
        /// </summary>
        public float carcassDampingFadeSpeed;

        /// <summary>
        /// Velocidad mínima ε [m/s] que se suma a |Vcx| para calcular el deslizamiento.
        /// Evita dividir entre cero con la moto parada. Típico: 0,01–0,1.
        /// </summary>
        public float referenceSpeedEpsilon;

        /// <summary>Valores por defecto razonables para una moto.</summary>
        public static TransientParams Default => new TransientParams
        {
            longitudinalCarcassStiffness = 250000f,
            lowSpeedThreshold = 1.5f,
            lowSpeedDampingLongitudinal = 8000f,
            lowSpeedDampingLateral = 5000f,
            carcassDampingLongitudinal = 0f,
            carcassDampingLateral = 800f,
            carcassDampingFadeSpeed = 12f,
            referenceSpeedEpsilon = 0.05f,
        };
    }

    /// <summary>
    /// Funciones de relajación del neumático (carcasa como muelle, modelo de Rill).
    /// </summary>
    public static class TransientSlip
    {
        /// <summary>Longitud de relajación base mínima [m].</summary>
        public const float MinRelaxationLength = 0.02f;

        /// <summary>Rigidez secante mínima [N], para no dividir entre cero.</summary>
        private const float MinSecantStiffness = 1e-3f;

        /// <summary>
        /// Velocidad de referencia V* = |Vcx| + ε [m/s] con la que se calcula el deslizamiento.
        /// </summary>
        public static float ReferenceSpeed(float Vcx, float epsilon)
        {
            return MathF.Abs(Vcx) + (epsilon > 0f ? epsilon : 0f);
        }

        /// <summary>
        /// Rigidez secante G = F_ss(s)/s [N]. Con deslizamiento casi nulo devuelve K0.
        /// Es la "pendiente media" de la curva hasta el punto actual: K0 en la zona
        /// lineal, y cada vez menor cuando el neumático satura.
        /// </summary>
        /// <param name="steadyForce">Fuerza estacionaria de la curva F_ss(s) [N].</param>
        /// <param name="slip">Deslizamiento s (κ o tan α).</param>
        /// <param name="initialStiffness">Rigidez en el origen K0 [N].</param>
        public static float SecantStiffness(float steadyForce, float slip, float initialStiffness)
        {
            if (MathF.Abs(slip) < 1e-4f)
                return initialStiffness > MinSecantStiffness ? initialStiffness : MinSecantStiffness;
            float g = steadyForce / slip;
            return g > MinSecantStiffness ? g : MinSecantStiffness;
        }

        /// <summary>
        /// Avanza la deformación de la carcasa u un paso de tiempo (Euler implícito).
        /// La fuerza resultante es c·u_nueva + d·(u_nueva − u)/h.
        /// </summary>
        /// <param name="u">Deformación actual [m].</param>
        /// <param name="slipVelocity">Velocidad de deslizamiento [m/s]: Vsx en longitudinal, Vcy en lateral.</param>
        /// <param name="referenceSpeed">V* = |Vcx| + ε [m/s].</param>
        /// <param name="secantStiffness">G = F_ss(s)/s [N].</param>
        /// <param name="carcassStiffness">c [N/m].</param>
        /// <param name="damping">d [N·s/m] (0 a velocidad normal).</param>
        /// <param name="h">Paso de tiempo [s].</param>
        /// <returns>Deformación nueva [m].</returns>
        public static float StepDeflection(float u, float slipVelocity, float referenceSpeed,
                                           float secantStiffness, float carcassStiffness, float damping, float h)
        {
            float denom = secantStiffness + damping * referenceSpeed;
            float source = h * secantStiffness * slipVelocity / denom;
            float decay = h * carcassStiffness * referenceSpeed / denom;
            return (u - source) / (1f + decay);
        }

        /// <summary>
        /// Paso de la carcasa con la huella "pegada" al suelo (moto parada o casi):
        /// la carcasa es un muelle puro, du/dt = −Vs, y solo resbala cuando su fuerza
        /// supera el agarre máximo (rozamiento estático). Por eso se recorta a [min, max].
        /// </summary>
        /// <param name="u">Deformación actual [m].</param>
        /// <param name="slipVelocity">Velocidad de deslizamiento [m/s].</param>
        /// <param name="h">Paso de tiempo [s].</param>
        /// <param name="minDeflection">Deformación mínima permitida [m] (fuerza máxima hacia atrás / c).</param>
        /// <param name="maxDeflection">Deformación máxima permitida [m] (fuerza máxima hacia delante / c).</param>
        public static float StepStick(float u, float slipVelocity, float h, float minDeflection, float maxDeflection)
        {
            float next = u - h * slipVelocity;
            if (next > maxDeflection) return maxDeflection;
            if (next < minDeflection) return minDeflection;
            return next;
        }

        /// <summary>
        /// Longitud de relajación longitudinal base σκ0 = Kx / c_x [m] (deslizamiento pequeño).
        /// </summary>
        public static float LongitudinalRelaxationLength(float Fz, in LongitudinalMFParams p, float carcassStiffness)
        {
            if (carcassStiffness <= 0f) return MinRelaxationLength;
            float sigma = LongitudinalMF.SlipStiffness(Fz, p) / carcassStiffness;
            return sigma < MinRelaxationLength ? MinRelaxationLength : sigma;
        }

        /// <summary>
        /// Longitud de relajación lateral base σα0 = f1·Fzo + f2·(Fz − Fzo) [m] (Pacejka 11.39).
        /// </summary>
        public static float LateralRelaxationLength(float Fz, in SimplifiedMotoTireParams p)
        {
            float sigma = p.f1 * p.Fz0 + p.f2 * (Fz - p.Fz0);
            return sigma < MinRelaxationLength ? MinRelaxationLength : sigma;
        }

        /// <summary>
        /// Rigidez lateral de la carcasa c_y = CFαo / σα [N/m], para que la relajación
        /// lateral coincida con la de Pacejka (11.33 y 11.39). Cossalter: 100–250 kN/m.
        /// </summary>
        public static float LateralCarcassStiffness(float Fz, in SimplifiedMotoTireParams p)
        {
            float cfAlpha0 = p.d1 * p.Fz0 + p.d2 * (Fz - p.Fz0);
            if (cfAlpha0 < 1f) cfAlpha0 = 1f;
            return cfAlpha0 / LateralRelaxationLength(Fz, p);
        }

        /// <summary>
        /// Amortiguamiento de baja velocidad que puede aguantar un cuerpo integrado con pasos
        /// explícitos de dt (Rigidbody de Unity): d ≤ ½·m/dt.
        /// <para>
        /// El cuerpo recibe −d·v durante todo el paso y no lo corrige hasta el siguiente, así que
        /// v_nueva ≈ (1 − d·dt/m)·v. Con d·dt/m &gt; 2 la velocidad cambia de signo y crece en cada
        /// paso (inestable); con d·dt/m = 1 se para en un paso. Se usa la mitad (½·m/dt) porque las
        /// dos ruedas empujan el mismo chasis y sus amortiguadores se suman.
        /// </para>
        /// </summary>
        /// <param name="damping">Amortiguamiento pedido [N·s/m].</param>
        /// <param name="contactMass">Masa efectiva en el punto de contacto [kg]; ≤ 0 = sin límite.</param>
        /// <param name="dt">Paso del cuerpo [s].</param>
        public static float LimitLowSpeedDamping(float damping, float contactMass, float dt)
        {
            if (contactMass <= 0f || dt <= 0f) return damping;
            float dMax = 0.5f * contactMass / dt;
            return damping < dMax ? damping : dMax;
        }

        /// <summary>
        /// Peso del amortiguamiento de baja velocidad: 1 parado, 0 a partir del umbral.
        /// Baja en línea recta entre medias.
        /// </summary>
        public static float LowSpeedWeight(float Vcx, float threshold)
        {
            if (threshold <= 0f) return 0f;
            float w = 1f - MathF.Abs(Vcx) / threshold;
            return w < 0f ? 0f : w;
        }
    }
}