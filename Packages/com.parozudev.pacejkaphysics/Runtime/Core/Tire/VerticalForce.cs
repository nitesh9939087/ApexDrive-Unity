// ============================================================================
//  VerticalForce.cs
//  Fuerza vertical Fz del neumático: un muelle + amortiguador radial.
//
//  Fuentes:
//    - Pacejka 11.E68: Fz = pz1·(F'zo/Ro)·max(ρz, 0) → un muelle lineal.
//    - Cossalter §2.5: rigidez radial típica de moto 100–200 kN/m (hasta 350).
//
//  Qué hace:
//    Fz = k·ρz + c·dρz/dt, y nunca negativa (el suelo empuja, no tira).
//    ρz es el hundimiento que calcula ToroidalContact.
//
//  El amortiguador c no viene en 11.E68. Lo añadimos porque sin él la rueda
//  rebota sobre el suelo como una pelota. Es un valor de ajuste.
//
//  Nota para la Fase 4: cuando haya suspensión, este muelle irá "en serie"
//  con ella (neumático + suspensión), como en una moto de verdad.
// ============================================================================

using System;

namespace ParozuDev.PacejkaPhysics.Core
{
    /// <summary>Rigidez y amortiguamiento radial del neumático.</summary>
    [Serializable]
    public struct RadialParams
    {
        /// <summary>Rigidez radial k [N/m]. Cossalter: 100–200 kN/m (hasta 350).</summary>
        public float stiffness;
        /// <summary>Amortiguamiento radial c [N·s/m]. Valor de ajuste.</summary>
        public float damping;

        /// <summary>Valores típicos de neumático delantero de moto.</summary>
        public static RadialParams DefaultFront => new RadialParams { stiffness = 150000f, damping = 1500f };

        /// <summary>Valores típicos de neumático trasero de moto (más ancho → más rígido).</summary>
        public static RadialParams DefaultRear => new RadialParams { stiffness = 180000f, damping = 1800f };
    }

    /// <summary>
    /// Fuerza vertical del neumático.
    /// </summary>
    public static class VerticalForce
    {
        /// <summary>
        /// Fz = k·ρz + c·dρz/dt, recortada a ≥ 0.
        /// </summary>
        /// <param name="penetration">Hundimiento ρz [m] (> 0 = apoyado).</param>
        /// <param name="penetrationRate">Velocidad de hundimiento dρz/dt [m/s] (> 0 = aplastándose más).</param>
        /// <param name="p">Rigidez y amortiguamiento radial.</param>
        /// <returns>Fz [N], siempre ≥ 0.</returns>
        public static float Compute(float penetration, float penetrationRate, in RadialParams p)
        {
            if (penetration <= 0f)
                return 0f;
            float fz = p.stiffness * penetration + p.damping * penetrationRate;
            return fz > 0f ? fz : 0f;
        }

        /// <summary>
        /// Hundimiento estático para una carga dada: ρz = Fz / k [m].
        /// Útil para colocar la rueda en su sitio al empezar.
        /// </summary>
        public static float StaticPenetration(float Fz, in RadialParams p)
        {
            return p.stiffness > 0f ? Fz / p.stiffness : 0f;
        }
    }
}