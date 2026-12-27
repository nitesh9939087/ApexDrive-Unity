# Changelog
Formato basado en [Keep a Changelog](https://keepachangelog.com/es-ES/1.1.0/); versiones según [Semantic Versioning](https://semver.org/lang/es/).

## [1.0.0] - 2026-12-21
### Añadido
- Sample "Moto demo" (`Samples~/MotoDemo`): moto completa con malla, prefab, neumáticos y mandos (IS_Moto), escena de pruebas, banco de neumático, cámara de persecución (`DemoChaseCamera`) y marcador (`DemoHud`).
- Menú de editor *Tools > Pacejka Physics > Copiar demo al sample del paquete* (solo en el proyecto de desarrollo).
- Licencia MIT (`LICENSE.md`).
- README y manual (`Documentation~/index.md`) con la referencia de cada ecuación (número y página del libro), la validación y las limitaciones.

### Cambiado
- `package.json`: descripción, palabras clave, licencia y declaración del sample.
- Los neumáticos de `Presets/` guardan ya sus parámetros de la Magic Formula (el trasero tomaba los del delantero por defecto).

## [0.6.0] - 2026-12-21
### Añadido
- Magic Formula de moto completa (Pacejka §11.6.1) con los parámetros de Sharp, Evangelou y Limebeer (2004):
  - `MotoMFLateral`: fuerza lateral pura con camber de "dos senos" (11.E19–E32) y flexibilidad de la carcasa para la relajación.
  - `MotoMFCombined`: deslizamiento combinado (11.E50–E67).
  - `MotoMFAligning`: momento autoalineante puro y combinado (11.E33–E49, E71–E79).
- Selector `LateralTireModel` (Simplificado / Magic Formula) en `TireModelParams` y `TireParametersAsset` (menú ⋮ "Usar Magic Formula de moto").
- `TireState.alphaPrev` (deriva transitoria del paso anterior, para Gxα).
- Tests: `MotoMFLateralTests`, `MotoMFCombinedTests`, `MotoMFAligningTests`, `TireModelMFTests` (EditMode) y `MagicFormulaMotoTests` (PlayMode).

## [0.5.2] - 2026-12-21
### Añadido
- `MotoRider`: piloto virtual (inclinación objetivo → par de manillar, en cascada; contramanillar emergente), asistencia de baja velocidad, control de velocidad, detección de caída y `StandUp()`.
- `MotoPlayerInput` y `RiderCommands` (ensamblado `ParozuDev.PacejkaPhysics.Input`, solo si el proyecto tiene el Input System): gas, freno, inclinación, cambio y levantar la moto.
- Tests: `RiderTests` (recta, escalón con giro estacionario de Cossalter §4.1, cambio de carril, arrancada, frenada, caída) y `RearSlipTests` (deriva trasera en curva).
### Cambiado
- `TireContactSensor` ignora todos los colliders de la propia moto (misma raíz).

## [0.5.1] - 2026-12-21
### Corregido
- Asentar la moto con `FreezeRotationZ` y soltarla dejaba el balanceo sin caer: los tests usan ahora un caballete por par (`TestMoto.SettleOnStand`).
- Vibración del neumático parado: el amortiguamiento de baja velocidad se limita a ½·m/Δt con la masa efectiva en el contacto (`MotoWheel.ForwardContactMass`, `LateralContactMass`).
- Modo de ~12 Hz de la carcasa entre 2 y 8 m/s: amortiguamiento propio de la carcasa (`carcassDampingLateral`), que se apaga a 12 m/s.
- Las fuerzas del neumático (también el amortiguamiento) se limitan al pico de agarre.

## [0.5.0] - 2026-12-18
### Añadido
- Moto completa sin piloto: `MotorcycleBody` (masa, centro de masas, inercias, geometría), `MotorcycleSteering` (conjunto delantero articulado), `MotoSuspension` (horquilla y basculante sin masa no suspendida), `MotoDrivetrain` (motor, embrague, cambio, cadena y frenos) y `MotoAerodynamics`.
- Núcleo: `MotorcycleGeometry`, `Suspension`, `Drivetrain`, `Aerodynamics`.
- Tests de la Fase 4 contra ejemplos de Cossalter y la transferencia de carga de Pacejka (11.21).

## [0.4.0] - 2026-12-18
### Añadido
- Contacto toroidal analítico (ToroidalContact) y Vec3 propio del Core.
- Fuerza vertical con rigidez y amortiguamiento radial (VerticalForce, RadialParams).
- TireAxes: conversión ISO ↔ Unity de fuerzas, momentos y velocidades.
- TireContactSensor: SphereCast del radio de corona con Raycast de respaldo.
- MotoWheel: rueda completa sobre Rigidbody, con reacción motor/freno y efecto giroscópico.
- TireTestRig y TelemetryRecorder (CSV) para ensayos.
- 101 tests EditMode y 13 PlayMode.

## [0.3.0] - 2026-12-16
### Añadido
- TireModel: neumático completo con relajación (carcasa como muelle, modelo de Rill/TMeasy), giro de rueda y subpasos.
- Comportamiento a baja velocidad: huella pegada con rozamiento estático y amortiguamiento de carcasa.
- WheelSpin: integración de la rueda con freno que no invierte el giro.
- TireParametersAsset: parámetros transitorios, inercia de rueda y ToModelParams().
- 83 tests EditMode.

## [0.2.0] - 2026-12-16
### Añadido
- MagicFormula genérica y fuerza longitudinal Fx (Pacejka 11.E9–E16), presets Sharp et al. 120/70 y 180/55.
- Modelo lateral de moto simplificado: Fy, Mz, Mx, σ (Pacejka 11.32–11.60, Tabla 11.1).
- Resistencia a la rodadura (Cooper, Cossalter §2.3).
- TireParametersAsset (ScriptableObject) con presets delantero y trasero.
- 50 tests EditMode.

## [0.1.0] - 2026-12-16
### Añadido
- Estructura del package: ensamblados Core (sin UnityEngine), Unity, Editor y Tests (EditMode/PlayMode).
- Documentation~/Convenciones.md con ejes, unidades y signos.
