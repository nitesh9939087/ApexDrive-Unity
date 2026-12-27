// ============================================================================
//  MagicFormula.cs
//  Fórmula mágica de Pacejka en su forma genérica (la "curva base").
//
//  Fuentes:
//    - Cossalter, Motorcycle Dynamics, §2.2 (Fig. 2-3).
//    - Pacejka, Tyre and Vehicle Dynamics, §4.3.
//
//  Qué hace:
//    Convierte un deslizamiento (x) en una fuerza (o momento) con la forma
//    típica de un neumático: sube casi recta, llega a un pico y luego cae
//    suavemente hasta una asíntota. Todas las curvas del neumático (Fx, Fy,
//    Mz...) reutilizan esta misma función con distintos B, C, D y E.
//
//  Significado de los coeficientes:
//    B = factor de rigidez  → controla la pendiente al principio.
//    C = factor de forma    → controla la asíntota: y(∞) = D·sin(π·C/2).
//    D = valor de pico      → la fuerza máxima (normalmente μ·Fz).
//    E = factor de curvatura→ redondea el pico y desplaza su posición.
//    La pendiente en el origen es B·C·D (la "rigidez" del neumático).
//
//  Ojo: esta clase no sabe nada de unidades ni de signos. Solo es matemática.
// ============================================================================

using System;

namespace ParozuDev.PacejkaPhysics.Core
{
    /// <summary>
    /// Fórmula mágica genérica: y = D·sin(C·atan(B·x − E·(B·x − atan(B·x)))).
    /// </summary>
    public static class MagicFormula
    {
        /// <summary>
        /// Evalúa la fórmula mágica en el punto <paramref name="x"/>.
        /// </summary>
        /// <param name="x">Deslizamiento de entrada (κ, tan α, ángulo...). Sin unidades o en rad.</param>
        /// <param name="B">Factor de rigidez.</param>
        /// <param name="C">Factor de forma.</param>
        /// <param name="D">Valor de pico (misma unidad que el resultado, p. ej. N).</param>
        /// <param name="E">Factor de curvatura (debe ser ≤ 1).</param>
        /// <returns>Valor de la curva en x (p. ej. una fuerza en N).</returns>
        public static float Evaluate(float x, float B, float C, float D, float E)
        {
            // Guardamos B·x porque aparece dos veces.
            float bx = B * x;

            // Término interior: B·x corregido por la curvatura E.
            // Si E = 0 queda simplemente atan(B·x).
            float inner = bx - E * (bx - MathF.Atan(bx));

            // Forma final: el seno del arcotangente da la subida, el pico y la caída.
            return D * MathF.Sin(C * MathF.Atan(inner));
        }
    }
}