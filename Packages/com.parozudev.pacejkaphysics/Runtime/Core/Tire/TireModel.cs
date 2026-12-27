// ============================================================================
//  TireModel.cs
//  El "director de orquesta" del neumático: junta todo lo de las Fases 1 y 2
//  en un único paso de simulación.
//
//  Orden en cada subpaso (h ≈ 1 ms):
//    1. Velocidades y deslizamientos "estacionarios":
//         Vsx = Vcx − Re·Ω ;  κ = −Vsx/V* ;  tan α = −Vcy/V*   (V* = |Vcx| + ε)
//    2. Fuerza longitudinal objetivo con la curva de Pacejka: Fx_ss(κ).
//    3. Carcasa longitudinal (muelle): u → Fx = c_x·u (+ amortiguamiento).
//       A baja velocidad se mezcla con la huella "pegada" (ver TransientSlip).
//    4. Fuerza lateral objetivo Fy_ss(α, γ, Fx) separada en dos partes:
//         - camber: Fy_ss(0, γ, Fx), instantánea (Cossalter: su relajación es
//           casi despreciable; Pacejka 11.28 la trata aparte).
//         - deriva: Fy_ss(α, γ, Fx) − Fy_ss(0, γ, Fx), con relajación.
//    5. Carcasa lateral (muelle): v → Fy = camber + c_y·v (+ amortiguamiento).
//    6. Momentos Mz y Mx con el ángulo de deriva "transitorio" α'.
//    7. Resistencia a la rodadura My.
//    8. Giro de la rueda Ω (WheelSpin) con la Fx de la carcasa.
//
//  Quién lo llama:
//    La capa Unity (Fase 3) en cada FixedUpdate, con Simulate(...) y varios
//    subpasos. La velocidad del chasis se congela durante los subpasos; solo
//    evolucionan Ω, u y v. Las fuerzas devueltas son la MEDIA de los subpasos.
//
//  Todo en ejes de contacto ISO (x adelante, y izquierda, z arriba), SI, radianes.
// ============================================================================

using System;

namespace ParozuDev.PacejkaPhysics.Core
{
    /// <summary>Estado del neumático que se guarda entre pasos.</summary>
    [Serializable]
    public struct TireState
    {
        /// <summary>Velocidad angular de la rueda Ω [rad/s]. Positiva = hacia delante.</summary>
        public float omega;
        /// <summary>Deformación longitudinal de la carcasa u [m] (milímetros, normalmente).</summary>
        public float deflectionX;
        /// <summary>Deformación lateral de la carcasa v [m] (solo la parte debida a la deriva).</summary>
        public float deflectionY;
        /// <summary>
        /// Deriva transitoria α' del paso anterior [rad]. La usa la MF para quitar Fx con la deriva
        /// (Gxα, 11.E51) antes de calcular la parte lateral del paso.
        /// </summary>
        public float alphaPrev;

        /// <summary>Estado de una rueda rodando libre a la velocidad dada, sin deformación.</summary>
        public static TireState Rolling(float speed, float Re)
            => new TireState { omega = Re > 0f ? speed / Re : 0f };
    }

    /// <summary>Lo que el exterior (capa Unity) le dice al neumático en cada paso.</summary>
    public struct TireInput
    {
        /// <summary>Velocidad del punto de contacto hacia delante [m/s].</summary>
        public float Vcx;
        /// <summary>Velocidad del punto de contacto hacia la izquierda [m/s].</summary>
        public float Vcy;
        /// <summary>Carga vertical [N]. ≤ 0 = rueda en el aire.</summary>
        public float Fz;
        /// <summary>Camber γ [rad]. Positivo = inclinada a la izquierda.</summary>
        public float gamma;
        /// <summary>Radio efectivo de rodadura Re [m].</summary>
        public float effectiveRadius;
        /// <summary>Par motor en la rueda [N·m].</summary>
        public float driveTorque;
        /// <summary>Par de freno [N·m], ≥ 0.</summary>
        public float brakeTorque;
        /// <summary>Coeficiente de resistencia a la rodadura fw (de TireParametersAsset).</summary>
        public float rollingCoefficient;
        /// <summary>Escala de fricción de la superficie (1 = asfalto seco, 0,5 = mojado...).</summary>
        public float frictionScale;
        /// <summary>
        /// Masa efectiva [kg] del cuerpo que empuja el neumático, medida en el punto de contacto
        /// hacia delante. Limita el amortiguamiento de baja velocidad (ver
        /// <see cref="TransientSlip.LimitLowSpeedDamping"/>). 0 = desconocida, sin límite.
        /// </summary>
        public float contactMassX;
        /// <summary>Lo mismo hacia la izquierda [kg]. 0 = sin límite.</summary>
        public float contactMassY;

        /// <summary>
        /// Crea una entrada. Úsalo en vez de "new TireInput()" para no olvidar frictionScale
        /// (un struct vacío tendría fricción 0 = hielo perfecto).
        /// </summary>
        public TireInput(float Vcx, float Vcy, float Fz, float gamma, float effectiveRadius,
                         float driveTorque = 0f, float brakeTorque = 0f,
                         float rollingCoefficient = 0f, float frictionScale = 1f)
        {
            this.Vcx = Vcx;
            this.Vcy = Vcy;
            this.Fz = Fz;
            this.gamma = gamma;
            this.effectiveRadius = effectiveRadius;
            this.driveTorque = driveTorque;
            this.brakeTorque = brakeTorque;
            this.rollingCoefficient = rollingCoefficient;
            this.frictionScale = frictionScale;
            contactMassX = 0f;
            contactMassY = 0f;
        }
    }

    /// <summary>Todos los parámetros que necesita el modelo completo.</summary>
    [Serializable]
    /// <summary>Qué modelo calcula la fuerza lateral y el momento autoalineante (Fase 6.4).</summary>
    public enum LateralTireModel
    {
        /// <summary>Modelo de moto simplificado de Pacejka (§11.2.4, Tabla 11.1), con elipse de fricción.</summary>
        Simplified = 0,
        /// <summary>Magic Formula de moto completa (§11.6.1, 11.E19–E79): camber de "dos senos", combinado y Mz.</summary>
        MagicFormula = 1,
    }

    public struct TireModelParams
    {
        public LongitudinalMFParams longitudinal;
        /// <summary>
        /// Modelo simplificado. Con MagicFormula se sigue usando su e3 (radio de corona) para la
        /// geometría del contacto.
        /// </summary>
        public SimplifiedMotoTireParams lateral;
        /// <summary>Modelo lateral elegido. 0 = simplificado (lo de siempre).</summary>
        public LateralTireModel lateralModel;
        /// <summary>MF: fuerza lateral pura y relajación (si lateralModel = MagicFormula).</summary>
        public MotoMFLateralParams mfLateral;
        /// <summary>MF: deslizamiento combinado.</summary>
        public MotoMFCombinedParams mfCombined;
        /// <summary>MF: momento autoalineante.</summary>
        public MotoMFAligningParams mfAligning;
        public TransientParams transient;
        /// <summary>Inercia de la rueda alrededor de su eje [kg·m²]. Típico: 0,5–0,9.</summary>
        public float wheelInertia;
    }

    /// <summary>Resultado de un paso (o la media de varios subpasos).</summary>
    public struct TireOutput
    {
        /// <summary>Fuerza longitudinal [N].</summary>
        public float Fx;
        /// <summary>Fuerza lateral [N].</summary>
        public float Fy;
        /// <summary>Momento autoalineante [N·m].</summary>
        public float Mz;
        /// <summary>Momento de vuelco geométrico [N·m]. NO aplicar si se usa contacto toroidal real.</summary>
        public float Mx;
        /// <summary>Momento de resistencia a la rodadura [N·m], con signo opuesto al giro.</summary>
        public float My;
        /// <summary>Deslizamiento longitudinal transitorio κ' (telemetría).</summary>
        public float kappa;
        /// <summary>Ángulo de deriva transitorio α' [rad] (telemetría).</summary>
        public float alpha;
        /// <summary>Deformación longitudinal de la carcasa [m] (telemetría).</summary>
        public float deflectionX;
        /// <summary>Deformación lateral de la carcasa [m] (telemetría).</summary>
        public float deflectionY;
        /// <summary>true si la rueda acabó el paso bloqueada/parada por el freno.</summary>
        public bool wheelStopped;
    }

    /// <summary>
    /// Modelo completo del neumático con relajación y giro de rueda.
    /// </summary>
    public static class TireModel
    {
        /// <summary>
        /// Avanza el neumático UN subpaso de tiempo h.
        /// </summary>
        public static TireOutput Step(ref TireState s, in TireInput i, in TireModelParams p, float h)
        {
            float Re = i.effectiveRadius > 0.01f ? i.effectiveRadius : 0.01f;

            // --- Rueda en el aire: sin fuerzas, la carcasa se relaja, la rueda gira libre ---
            if (i.Fz <= 0f)
            {
                s.deflectionX = 0f;
                s.deflectionY = 0f;
                s.alphaPrev = 0f;
                s.omega = WheelSpin.Step(s.omega, p.wheelInertia, i.driveTorque, i.brakeTorque,
                                         0f, Re, h, out bool stoppedAir);
                return new TireOutput { wheelStopped = stoppedAir };
            }

            // Fricción de la superficie: se aplica a copias locales de los parámetros.
            LongitudinalMFParams lon = p.longitudinal;
            lon.lambdaMuX *= i.frictionScale;
            SimplifiedMotoTireParams lat = p.lateral;
            lat.d4 *= i.frictionScale;
            bool mf = p.lateralModel == LateralTireModel.MagicFormula;
            MotoMFLateralParams mfLat = p.mfLateral;
            mfLat.lambdaMuY *= i.frictionScale;

            // Peso de baja velocidad: 1 parado, 0 por encima del umbral. Controla el
            // amortiguamiento de la carcasa y la mezcla con el modelo "pegado".
            float w = TransientSlip.LowSpeedWeight(i.Vcx, p.transient.lowSpeedThreshold);
            float wc = TransientSlip.LowSpeedWeight(i.Vcx, p.transient.carcassDampingFadeSpeed);
            float dX = MathF.Max(w * p.transient.lowSpeedDampingLongitudinal, wc * p.transient.carcassDampingLongitudinal);
            float dY = MathF.Max(w * p.transient.lowSpeedDampingLateral, wc * p.transient.carcassDampingLateral);

            // ---------------------------------------------------------------
            // 1) Deslizamientos estacionarios
            // ---------------------------------------------------------------
            float Vref = TransientSlip.ReferenceSpeed(i.Vcx, p.transient.referenceSpeedEpsilon);
            float Vsx = i.Vcx - Re * s.omega;
            float kappaSS = -Vsx / Vref;
            float tanAlphaSS = -i.Vcy / Vref;
            float alphaSS = MathF.Atan(tanAlphaSS);

            // ---------------------------------------------------------------
            // 2–3) Longitudinal: objetivo de Pacejka + carcasa como muelle
            // ---------------------------------------------------------------
            // MF: la deriva le quita fuerza longitudinal (Gxα, 11.E50–E54), con la deriva transitoria
            // del paso anterior. Con un mínimo, para que la rigidez de la carcasa nunca llegue a 0.
            float GxA = 1f;
            if (mf)
            {
                GxA = MotoMFCombined.WeightX(s.alphaPrev, kappaSS, i.gamma, p.mfCombined);
                if (GxA < 0.05f) GxA = 0.05f;
            }
            float FxSS = GxA * LongitudinalMF.PureFx(kappaSS, i.Fz, lon);
            float KxPure = LongitudinalMF.SlipStiffness(i.Fz, lon);
            float Kx = GxA * KxPure;
            float Gx = TransientSlip.SecantStiffness(FxSS, kappaSS, Kx);
            float cX = p.transient.longitudinalCarcassStiffness;

            float uOld = s.deflectionX;
            s.deflectionX = TransientSlip.StepDeflection(uOld, Vsx, Vref, Gx, cX, dX, h);
            if (w > 0f)
            {
                // Baja velocidad: mezcla con la huella "pegada" (rozamiento estático hasta el pico).
                float uMax = GxA * LongitudinalMF.PeakForce(i.Fz, lon) / cX;
                float uStick = TransientSlip.StepStick(uOld, Vsx, h, -uMax, uMax);
                s.deflectionX = w * uStick + (1f - w) * s.deflectionX;
            }
            float FxSpring = cX * s.deflectionX;
            float Fx = FxSpring + dX * (s.deflectionX - uOld) / h;
            // El amortiguador de baja velocidad tampoco puede pasar del rozamiento:
            // la huella no empuja más que el pico, se mueva como se mueva (Fase 5.0:
            // parada y con el manillar cayendo salían 6 kN laterales con 1,3 kN de carga).
            float FxMax = GxA * LongitudinalMF.PeakForce(i.Fz, lon);
            if (Fx > FxMax) Fx = FxMax;
            else if (Fx < -FxMax) Fx = -FxMax;

            // ---------------------------------------------------------------
            // 4–5) Lateral: camber instantáneo + deriva con carcasa como muelle
            // ---------------------------------------------------------------
            LateralTireOutput latSS, latCamber;
            float cY;
            float kappaT = Gx > 0f ? FxSpring / Gx : 0f;    // κ' del muelle (lo que "ve" Gyκ)
            if (mf)
            {
                // MF (11.E19, E58–E59): Fy = Gyκ·Fy0(α, γ); el peso por κ usa el κ' de la carcasa.
                float Gyk = MotoMFCombined.WeightY(alphaSS, kappaT, i.gamma, p.mfCombined);
                float Dy = MotoMFLateral.PeakForce(i.gamma, i.Fz, mfLat);
                latSS = new LateralTireOutput { Fy = Gyk * MotoMFLateral.PureFy(alphaSS, i.gamma, i.Fz, mfLat), PeakForce = Gyk * Dy };
                latCamber = new LateralTireOutput { Fy = Gyk * MotoMFLateral.PureFy(0f, i.gamma, i.Fz, mfLat), PeakForce = Gyk * Dy };
                // Pendiente de la parte de deriva en α = 0 con este camber (con camber grande es menor que Kyα).
                const float da = 1e-3f;
                float k0 = (MotoMFLateral.PureFy(da, i.gamma, i.Fz, mfLat) - MotoMFLateral.PureFy(0f, i.gamma, i.Fz, mfLat)) / da;
                latSS.CorneringStiffness = Gyk * (k0 > 1f ? k0 : 1f);
                cY = MotoMFLateral.CarcassStiffness(i.Vcx, mfLat);
                if (cY <= 0f) cY = TransientSlip.LateralCarcassStiffness(i.Fz, lat);
            }
            else
            {
                latSS = SimplifiedMotoTire.Evaluate(alphaSS, i.gamma, i.Fz, Fx, lat);
                latCamber = SimplifiedMotoTire.Evaluate(0f, i.gamma, i.Fz, Fx, lat);
                cY = TransientSlip.LateralCarcassStiffness(i.Fz, lat);
            }
            float FySlipSS = latSS.Fy - latCamber.Fy;
            float Gy = TransientSlip.SecantStiffness(FySlipSS, tanAlphaSS, latSS.CorneringStiffness);

            float vOld = s.deflectionY;
            s.deflectionY = TransientSlip.StepDeflection(vOld, i.Vcy, Vref, Gy, cY, dY, h);
            if (w > 0f)
            {
                // Baja velocidad: la fuerza total (camber + muelle) no puede pasar del pico D.
                float vMax = ( latSS.PeakForce - latCamber.Fy) / cY;
                float vMin = (-latSS.PeakForce - latCamber.Fy) / cY;
                if (vMax < 0f) vMax = 0f;
                if (vMin > 0f) vMin = 0f;
                float vStick = TransientSlip.StepStick(vOld, i.Vcy, h, vMin, vMax);
                s.deflectionY = w * vStick + (1f - w) * s.deflectionY;
            }
            float FySpring = cY * s.deflectionY;
            float Fy = latCamber.Fy + FySpring + dY * (s.deflectionY - vOld) / h;
            float FyMax = latSS.PeakForce;
            if (FyMax > 0f)
            {
                if (Fy > FyMax) Fy = FyMax;
                else if (Fy < -FyMax) Fy = -FyMax;
            }

            // ---------------------------------------------------------------
            // 6) Deslizamientos transitorios equivalentes y momentos
            // ---------------------------------------------------------------
            // κ' y α' son los deslizamientos que darían la fuerza actual del muelle.
            float kappa = kappaT;
            float alpha = MathF.Atan(FySpring / Gy);
            s.alphaPrev = alpha;
            float Mz, Mx;
            if (mf)
            {
                // 11.E71–E79. Mx = 0: el vuelco lo da el contacto toroidal (no hay qsx en la fuente).
                Mz = MotoMFAligning.Combined(alpha, kappa, i.gamma, i.Fz, Fx, Fy, KxPure, mfLat, p.mfCombined, p.mfAligning).Mz;
                Mx = 0f;
            }
            else
            {
                LateralTireOutput latNow = SimplifiedMotoTire.Evaluate(alpha, i.gamma, i.Fz, Fx, lat);
                Mz = latNow.Mz;
                Mx = latNow.Mx;
            }

            // ---------------------------------------------------------------
            // 7) Resistencia a la rodadura (magnitud ≥ 0)
            // ---------------------------------------------------------------
            float MyMagnitude = RollingResistance.Moment(i.rollingCoefficient, i.Fz, Re);

            // ---------------------------------------------------------------
            // 8) Giro de la rueda. Freno y rodadura se oponen al giro.
            // ---------------------------------------------------------------
            s.omega = WheelSpin.Step(s.omega, p.wheelInertia, i.driveTorque,
                                     i.brakeTorque + MyMagnitude, Fx, Re, h, out bool stopped);

            return new TireOutput
            {
                Fx = Fx,
                Fy = Fy,
                Mz = Mz,
                Mx = Mx,
                My = s.omega > 0f ? -MyMagnitude : (s.omega < 0f ? MyMagnitude : 0f),
                kappa = kappa,
                alpha = alpha,
                deflectionX = s.deflectionX,
                deflectionY = s.deflectionY,
                wheelStopped = stopped,
            };
        }

        /// <summary>
        /// Avanza el neumático un paso de física completo dt, dividido en <paramref name="substeps"/>
        /// subpasos. Devuelve la MEDIA de las fuerzas (lo que se aplica una vez al Rigidbody).
        /// κ', α', deformaciones y wheelStopped son los del último subpaso.
        /// </summary>
        public static TireOutput Simulate(ref TireState s, in TireInput i, in TireModelParams p, float dt, int substeps)
        {
            if (substeps < 1) substeps = 1;
            float h = dt / substeps;

            // El cuerpo solo ve la fuerza media de este paso y no reacciona hasta el siguiente:
            // el amortiguador de baja velocidad no puede ser más fuerte de lo que ese cuerpo
            // aguanta en un paso explícito (Fase 5.1: parada, la fuerza lateral saltaba de un
            // tope de agarre al otro en cada paso).
            TireModelParams q = p;
            q.transient.lowSpeedDampingLongitudinal =
                TransientSlip.LimitLowSpeedDamping(q.transient.lowSpeedDampingLongitudinal, i.contactMassX, dt);
            q.transient.lowSpeedDampingLateral =
                TransientSlip.LimitLowSpeedDamping(q.transient.lowSpeedDampingLateral, i.contactMassY, dt);
            q.transient.carcassDampingLongitudinal =
                TransientSlip.LimitLowSpeedDamping(q.transient.carcassDampingLongitudinal, i.contactMassX, dt);
            q.transient.carcassDampingLateral =
                TransientSlip.LimitLowSpeedDamping(q.transient.carcassDampingLateral, i.contactMassY, dt);

            TireOutput sum = default;
            TireOutput last = default;
            for (int k = 0; k < substeps; k++)
            {
                last = Step(ref s, i, q, h);
                sum.Fx += last.Fx;
                sum.Fy += last.Fy;
                sum.Mz += last.Mz;
                sum.Mx += last.Mx;
                sum.My += last.My;
            }

            float inv = 1f / substeps;
            last.Fx = sum.Fx * inv;
            last.Fy = sum.Fy * inv;
            last.Mz = sum.Mz * inv;
            last.Mx = sum.Mx * inv;
            last.My = sum.My * inv;
            return last;
        }
    }
}