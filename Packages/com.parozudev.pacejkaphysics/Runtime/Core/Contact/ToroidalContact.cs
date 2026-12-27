// ============================================================================
//  ToroidalContact.cs
//  Punto de contacto de un neumático de moto (un TORO, no un disco) con el suelo.
//
//  Fuentes:
//    - Sharp, Evangelou y Limebeer (2004): el vector rueda → centro de la
//      corona tiene longitud fija (R − ρ) y apunta "hacia abajo" dentro del
//      plano de la rueda; desde ahí se baja ρ por la normal del suelo.
//    - Pacejka §11.2 (Fig. 11.2): radio de corona rc, contacto que se desplaza
//      lateralmente al inclinar la moto.
//    - Cossalter §2.3: radio efectivo de rodadura R0 ≈ R − (R − h)/3.
//
//  Por qué un toro:
//    Un neumático de moto tiene la sección redonda (radio de corona ρ). Al
//    inclinar la moto, el punto que toca el suelo se desplaza por la corona
//    hacia el lado de la curva. Ese desplazamiento es el que crea el momento
//    de vuelco Mx = −ρ·Fz·tanγ (Pacejka 11.60). Si aplicamos las fuerzas en
//    este punto real, ese momento sale SOLO; no hay que sumarlo aparte.
//
//  Geometría (C = centro de la rueda, â = eje de la rueda hacia su derecha,
//  n̂ = normal del suelo, Q = un punto del suelo, R = radio exterior, ρ = corona):
//    1. ê  = −normalizar(n̂ − (n̂·â)·â)   dirección "hacia abajo" en el plano de la rueda
//    2. Cc = C + (R − ρ)·ê               centro de la sección de la corona
//    3. d  = (Cc − Q)·n̂                  altura del centro de la corona sobre el suelo
//    4. ρz = ρ − d                        cuánto se hunde el neumático (> 0 = apoyado)
//    5. P  = Cc − d·n̂                     punto de contacto, sobre la superficie del suelo
//    6. γ  = asin(â·n̂)                    camber (> 0 = inclinada a la izquierda)
//    7. x̂ = normalizar(â × n̂) adelante ; ŷ = x̂ × n̂ izquierda ; n̂ arriba
//
//  Unidades: metros y radianes. Funciona con vectores de cualquier mundo
//  (los de Unity, en nuestro caso).
// ============================================================================

using System;

namespace ParozuDev.PacejkaPhysics.Core
{
    /// <summary>Resultado del cálculo de contacto.</summary>
    public struct ContactResult
    {
        /// <summary>true si el neumático toca el suelo (se hunde algo).</summary>
        public bool inContact;
        /// <summary>Punto de contacto sobre la superficie del suelo (mundo). Aquí se aplican las fuerzas.</summary>
        public Vec3 point;
        /// <summary>Dirección de avance x̂ (ISO x), en el plano del suelo.</summary>
        public Vec3 forward;
        /// <summary>Dirección lateral ŷ hacia la izquierda (ISO y), en el plano del suelo.</summary>
        public Vec3 left;
        /// <summary>Normal del suelo n̂ (ISO z).</summary>
        public Vec3 normal;
        /// <summary>Cuánto se hunde el neumático ρz [m] (> 0 si hay contacto).</summary>
        public float penetration;
        /// <summary>Camber γ [rad]. Positivo = rueda inclinada a la izquierda.</summary>
        public float camber;
        /// <summary>Radio cargado aproximado R − ρz [m].</summary>
        public float loadedRadius;
        /// <summary>Radio efectivo de rodadura Re ≈ R − ρz/3 [m] (Cossalter §2.3).</summary>
        public float effectiveRadius;
    }

    /// <summary>
    /// Contacto analítico entre un neumático toroidal y un plano.
    /// </summary>
    public static class ToroidalContact
    {
        /// <summary>
        /// Calcula el contacto del neumático con el plano del suelo.
        /// </summary>
        /// <param name="wheelCenter">Centro de la rueda C (mundo).</param>
        /// <param name="axleRight">Eje de giro de la rueda, unitario, apuntando a su DERECHA (transform.right en Unity).</param>
        /// <param name="groundPoint">Cualquier punto del plano del suelo Q (p. ej. hit.point).</param>
        /// <param name="groundNormal">Normal del suelo n̂, unitaria (p. ej. hit.normal).</param>
        /// <param name="radius">Radio exterior del neumático R [m].</param>
        /// <param name="crownRadius">Radio de la corona ρ [m] (≤ R).</param>
        public static ContactResult Solve(Vec3 wheelCenter, Vec3 axleRight, Vec3 groundPoint, Vec3 groundNormal,
                                          float radius, float crownRadius)
        {
            var r = new ContactResult();

            Vec3 n = groundNormal.Normalized;
            Vec3 a = axleRight.Normalized;
            if (crownRadius > radius) crownRadius = radius;
            if (crownRadius < 0f) crownRadius = 0f;

            // 1) Dirección hacia el suelo dentro del plano de la rueda.
            //    Si el eje es casi paralelo a la normal (rueda tumbada en el suelo)
            //    no hay "abajo" en el plano de la rueda: sin contacto de rodadura.
            float aDotN = Vec3.Dot(a, n);
            Vec3 inPlaneUp = n - aDotN * a;
            if (inPlaneUp.Length < 1e-3f)
                return r;
            Vec3 down = -inPlaneUp.Normalized;

            // 2) Centro de la corona.
            Vec3 crownCenter = wheelCenter + (radius - crownRadius) * down;

            // 3–4) Altura sobre el suelo y hundimiento.
            float height = Vec3.Dot(crownCenter - groundPoint, n);
            float penetration = crownRadius - height;

            // 5) Punto de contacto sobre la superficie.
            r.point = crownCenter - height * n;

            // 6) Camber (con signo).
            float s = aDotN;
            if (s > 1f) s = 1f;
            if (s < -1f) s = -1f;
            r.camber = MathF.Asin(s);

            // 7) Ejes del contacto (ISO): adelante, izquierda, arriba.
            r.normal = n;
            r.forward = Vec3.Cross(a, n).Normalized;
            r.left = Vec3.Cross(r.forward, n);

            r.penetration = penetration;
            r.inContact = penetration > 0f;

            float p = penetration > 0f ? penetration : 0f;
            r.loadedRadius = radius - p;
            r.effectiveRadius = radius - p / 3f;
            return r;
        }
    }
}