# Nivel 3 · Fortaleza Aérea Sci-Fi (`Assets/00_Scenes/ShootEmUp_03.unity`)

Nivel híbrido **Shoot 'em up + Beat 'em up** (~450 m, 5 tramos) con estética de **Fortaleza Sci-Fi** (*Forgotten Worlds* + *Legendary Wings*), exclusivo para **Character 3 (Animal Ágil)** y **Character 4 (Valkiria)** animados con **Universal Animation Library** (`UAL1_Standard.fbx` y `UAL2_Standard.fbx`), y **multijugador online cooperativo con Photon Fusion**.

## Personajes exclusivos del Nivel 3

- **Jugador 1 (Host) · Animal Ágil (`Character3_Animal.fbx` + UAL1/UAL2)**: mayor velocidad y salto, disparos rápidos de arco y **Flecha Cargada Perforante** (`R` o mantén `G` / Clic Derecho).
- **Jugador 2 (Cliente) · Valkiria (`Character4_Valkiria.fbx` + UAL1/UAL2)**: **abanico de 3 flechas** tanto a pie como en vuelo 360°, **alas 3D animadas** (`LeftWing`/`RightWing`), armadura ligera y **vuelo limitado de 2 segundos** en modo a pie (mantén `Espacio` en el aire).

*(En modo local, `Tab` alterna el control entre Animal Ágil y Valkiria. En modo Online Photon Fusion, el Anfitrión controla a Animal Ágil y el Invitado controla a Valkiria.)*

## Modelos 3D Sci-Fi y Shaders URP personalizados

- **Modelos 3D creados en Blender** (`Assets/07_Models/SciFiFortress/`): `SciFi_Tower.fbx`, `SciFi_Arch.fbx`, `SciFi_Turret.fbx`, `SciFi_Drone.fbx`, `SciFi_Gunship.fbx` y `SciFi_Core.fbx`.
- **Shaders URP HLSL** (`Assets/03_ShootEmUp/Shaders/`):
  - `Kingdoms/SciFiHullGrid`: blindaje metálico con paneles biselados, circuitos de neón animados y borde Fresnel.
  - `Kingdoms/SciFiForcefield`: campos de fuerza holográficos translúcidos con líneas de escaneo para portales, barreras y el escudo del Reactor.
  - `Kingdoms/SciFiSpaceHorizon`: horizonte espacial con nebulosa, franja cyber y estrellas centelleantes.

## Estructura (5 tramos · ~450 m)

1. **`01 · Entrada Beat em up` (`X = 0..48`)**: transición de muralla a plataforma de atraque Sci-Fi, fosa con penalización de caída y recuperación segura (`-25 HP`), **viga baja Sci-Fi para agacharse (`S`/`↓`)**, oleadas de enemigos y **Punto de Vuelo 01** con barrera protectora de borde.
2. **`02 · Asalto Aéreo Sci-Fi 360°` (`X = 48..208`)**: 12 torres blindadas Sci-Fi, 9 torretas domo de plasma, 3 arcos de hangar Sci-Fi, 14 drones interceptores, 3 cañoneros pesados y **Zona de Aterrizaje + Checkpoint 1**.
3. **`03 · Cámara Cerrada` (`X = 208..298`)**: caverna de 3 pisos estilo *Legendary Wings* con **4 escaleras trepables**, pasaje bajo agachado, 7 serpientes centinela, 5 patrullas, Vida Extra secreta, compuerta holográfica de fuerza y **Punto de Vuelo 02**.
4. **`04 · Cañón Aéreo Sci-Fi 360°` (`X = 298..398`)**: cañón blindado de alta intensidad con torretas, drones, cañoneros y **Checkpoint aéreo 2**.
5. **`05 · Reactor Final` (`X = 398..450`)**: escolta de torres + **Reactor de la Fortaleza** con escudo holográfico → Victoria.

## Multijugador Online (Photon Fusion)

1. En Play Mode pulsa **`Multijugador Online (2P)`** en el HUD superior izquierdo.
2. Escribe el mismo nombre de sala (ej. `fortaleza-03`) en ambos equipos: uno pulsa **`Crear sala (Host)`** (Animal Ágil) y el otro **`Entrar (Cliente)`** (Valkiria).
3. También se puede probar el Nivel 3 de forma automática desde el menú `Battle in Kingdoms > Nivel 3 > Verificar Nivel 3 en Play Mode`.
