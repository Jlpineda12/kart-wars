---
name: kart-wars-level-design
description: Arquitecto de Diseño de Niveles (Level Design) y Technical Artist para "Kart Wars". Especializado en crear circuitos orgánicos multi-superficie (donde la pista NO es solo asfalto, sino arena, nieve, roca, agua o estructuras vivas), con flujo ininterrumpido (Momentum-First), integración táctica de Pits y Línea de Meta, atajos de riesgo/recompensa, saltarinas y obstáculos animados.
---

# Filosofía Central de "Kart Wars": "El Mundo ES la Pista"
El mayor error de un juego de karts genérico es construir una "cinta de carretera gris" y pegarla encima de un escenario. En *Kart Wars*, **la pista NO tiene que ser una carretera**: el jugador conduce directamente sobre playas de arena, glaciares de hielo, ríos poco profundos, puentes de tablas podridas, el lomo de una montaña de roca volcánica, tejados de un pueblo o plataformas mecánicas. 

Cada circuito combina esta **integración orgánica con el terreno** junto con el **ADN táctico de su zona de Pits y Línea de Meta**, garantizando que ninguna vuelta se sienta como un circuito de carreras convencional y manteniendo un flujo de velocidad 100% libre de atascos.

---

# 1. El Suelo Orgánico: Pistas Sin Carretera (Multi-Surface Design)
Prohibido hacer que el 100% del circuito sea una tira uniforme de asfalto con barandillas metálicas. La superficie de conducción debe mutar según el sector del mapa:

### A. Tipos de Superficie Conducible (100% Velocidad en Trazada)
* **Terreno Natural Abierto:**
  * **Arena y Dunas:** Playas anchas donde el límite de un lado es el mar (agua profunda) y del otro son acantilados o palmeras, sin muros artificiales.
  * **Nieve Pisada y Hielo:** Laderas de montaña donde la pista es simplemente un sendero esculpido en el glaciar o un lago congelado (con menor agarre lateral en el hielo para alargar los derrapes, pero sin frenar la velocidad punta).
  * **Tierra, Barro Compacto y Roca Viva:** Caminos de herradura que atraviesan cañones, el suelo de piedra de una caverna o el borde de un cráter volcánico sobre magma enfriado.
  * **Agua Poco Profunda (Arroyos / Orillas):** Tramos donde los karts conducen directamente sobre una capa fina de agua levantando espuma, sin perder velocidad a menos que se adentren en la zona profunda.
* **Estructuras No Convencionales:**
  * **Madera y Puentes Colgantes:** Muelles pesqueros, pasarelas de minas o puentes de sogas que vibran al pasar.
  * **Arquitectura Habitada:** Escaleras anchas de piedra en un pueblo (que hacen vibrar el kart y dan micro-saltos al bajar), plazas empedradas, alfombras dentro de un castillo/templo o el techo de un tren/barco.

### B. Cómo Guiar al Jugador cuando NO hay Carretera (*Natural Wayfinding*)
Si quitas el asfalto y las vallas de metal, el jugador nunca debe perderse ni dudar de hacia dónde va la pista. Usa **Semiótica Ambiental**:
1. **Contraste de Textura y Huellas:** En arena, nieve o tierra, la zona óptima de conducción tiene un tono ligeramente distinto y **marcas de rodadas previas (huellas de neumáticos sutiles en el shader)** que indican por dónde pasan los karts.
2. **Bordes Naturales (*Organic Framing*):** En lugar de barandillas de metal, delimita el camino con filas de rocas, montículos de nieve acumulada, antorchas, banderines clavados en la arena, estalagmitas en cuevas o muros de adobe en pueblos.
3. **Guía por Elementos de Gameplay:** Usa hileras de monedas/ítems, flechas luminosas integradas en carteles de madera o la propia inclinación del terreno (un cañón en forma de "U" te lleva naturalmente por el centro).

---

# 2. El Corazón Táctico: Línea de Meta y Zona de Pits
Aunque el resto del mapa sea salvaje (arena, nieve, cuevas), la **Zona de Meta y Pits** es el ancla competitiva de *Kart Wars*:

* **Integración Temática de Meta y Pits:**
  * La Meta y los Pits no tienen que ser un estadio de Fórmula 1 gris; deben construirse con los materiales del mapa (ej. un campamento base de madera y lonas en el volcán nevado, un muelle de contrabandistas en la playa, o una herrería en un castillo).
* **Geometría de la Gran Recta Bifurcada:**
  * **Carril Principal de Meta:** Ancho (4-5 karts en paralelo), con el arco de meta temático, público animado a los lados y cajas de ítems iniciales.
  * **Carril de Pits (Pit-Stop Táctico):** Un carril paralelo segregado antes de cruzar la meta.
    * **Entrada fluida:** Bifurcación en ángulo suave ($15^\circ$ a $25^\circ$), nunca un giro brusco de $90^\circ$.
    * **Salida con Impulso:** El carril de Pits debe terminar con un **Boost Pad de reincorporación** (fuego geotérmico, rampa de viento o panel mecánico) para que el jugador salga a máxima velocidad al reintegrarse al circuito.

---

# 3. Tipología de Atajos (Shortcuts) de Alto Nivel
Cada circuito debe incluir **3 tipos de atajos** distribuidos a lo largo de la vuelta:

1. **Atajos de Recursos (Heavy Terrain Cut):**
   * En el interior de una curva amplia de arena compacta o tierra, hay una zona de **terreno pesado** (arena movediza, nieve virgen profunda, pantano o ceniza suelta).
   * Sin turbo reduce la velocidad al 50%. **Con un Turbo/Habilidad activa**, el kart ignora la penalización, levanta partículas masivas de arena/nieve y recorta la curva entera.
2. **Atajos de Precisión y Saltarinas (Skill-Based / Bounce Shortcuts):**
   * No requieren ítems, sino puntería: tomar una rampa natural (una roca inclinada o duna) en el borde de un abismo para rebotar sobre la cabeza de una **Saltarina** (hongo gigante, géiser solidificado, lona de un puesto de mercado, tambor tribal) y cruzar por el aire hacia un tramo adelantado.
3. **Atajos Dinámicos o de Ventana de Tiempo (Timing Shortcuts):**
   * Caminos cortos que se abren por intervalos: una ola del mar que se retira dejando al descubierto un banco de arena con turbos, una compuerta de mina que se levanta o una grieta volcánica que deja de escupir fuego durante 5 segundos.

---

# 4. Mecánicas Elásticas: "Las Saltarinas" y Terreno Reactivo
* **Saltarinas (Bounce Pads) en Serie:**
  * Secuencias de 2 o 3 objetos elásticos integrados en el bioma (ej. burbujas de lodo volcánico, toldos de casas en un pueblo, medusas gigantes en el agua o trampolines mecánicos).
  * **Física Momentum-First:** Al tocar una saltarina, el script de Unity debe **conservar el 100% de la velocidad horizontal (`velocity.x, velocity.z`)** e inyectar fuerza vertical limpia. Si el jugador encadena los rebotes, accede a una ruta elevada (sobre los tejados de un pueblo o sobre una cornisa de roca); si falla, cae en la ruta natural de abajo sin frenarse en seco.
* **Ondulaciones del Terreno (Bump & Trick Zones):**
  * En tramos de arena, nieve o tierra, crea dunas o montículos suaves consecutivos. Si el jugador salta en la cresta de cada duna, obtiene pequeños impulsos (*Trick Boosts*), haciendo que conducir en línea recta sea interactivo.

---

# 5. Peligros Animados que Complican la Conducción (Sin Frenar en Seco)
Los obstáculos animados deben obligar a **zigzaguear, saltar o leer el terreno**, nunca actuar como muros estáticos que clavan el kart a $0\text{ km/h}$:

1. **Barrido Transversal (Sweeping Hazards):**
   * Bolas de nieve o rocas ardientes que ruedan por la ladera cruzando el camino de tierra y caen al precipicio; cangrejos gigantes en la arena, o manadas de animales/vehículos que cruzan una intersección.
2. **Elevación Cíclica (Vertical Hazards / Ramp Makers):**
   * Géiseres de agua/lava o raíces gigantes que levantan el suelo de tierra/roca formando una rampa temporal. Si los tomas cuando están arriba, te lanzan hacia un camino superior; si te golpean de frente al subir, te hacen dar un giro sin detener tu avance del todo.
3. **Aplastadores Alternados (Rhythm Hazards):**
   * Estalactitas que caen, martillos de forja o troncos oscilantes que bloquean el lado izquierdo o derecho de forma alternada (*patrón A-B-A*), premiando al jugador que cambia de carril con derrape fluido.
4. **Fuerzas de Empuje Ambiental (Push Hazards):**
   * Olas en la playa que suben por la arena y empujan lateralmente a los karts, ventiscas de nieve en cumbres abiertas o ríos de corriente rápida que desvían ligeramente la trayectoria hacia bordes sin valla.

---

# 6. Estructura de los 4 Actos (Cambio de Superficie y Ambiente por Vuelta)

Ningún mapa puede mantener la misma superficie ni el mismo aspecto visual durante toda la vuelta. Diseña cada circuito con esta transición en 4 sectores:

| Sector | Propósito y Ambiente | Superficie y Elementos Clave |
| :--- | :--- | :--- |
| **Sector 1 (0-25%)** | **Meta, Pits y Travesía Civilizada** | **Superficie:** Empedrado, madera o pavimento desgastado. Incluye Arco de Meta, **Carril de Pits con Boost de salida**, paso por en medio de un pueblo/campamento y primer atajo de terreno pesado. |
| **Sector 2 (25-50%)** | **Terreno Abierto Salvaje y Ascenso** | **Superficie:** La carretera desaparece. Conduces sobre **arena, nieve, tierra o roca viva** subiendo una montaña o bordeando una costa con precipicio abierto y una ruta aérea de **Saltarinas**. |
| **Sector 3 (50-75%)** | **El Interior / Contraste Extremo** | **Superficie:** Piedra de caverna, hielo cristalino, puentes sobre lava o suelo inundado. Cambio radical de iluminación, bifurcación (*Split Path*) y **peligros animados** (rocas, géiseres, péndulos). |
| **Sector 4 (75-100%)** | **Clímax Aéreo y Decisión de Pits** | **Superficie:** Descenso en dunas/rampas naturales con un gran salto final sobre el abismo. Al aterrizar, el terreno natural se conecta con la bifurcación táctica: **entrada a Pits o recta de Meta**. |

---

# 7. Reglas de Geometría y Física Anti-Atascos (Blender + Unity)
1. **Transiciones Suaves entre Superficies (Blender Geometry Nodes):**
   * El paso de empedrado a tierra, o de roca a nieve, nunca debe tener un escalón físico que rebote mal al kart. Usa un malla continua o solapa los *colliders* con rampas invisibles suaves, cambiando la apariencia visual mediante **Vertex Colors + Shader Graph** (Splatmap de 4 texturas: Superficie Principal, Camino Pisado, Off-Road Pesado y Roca de Acantilado).
2. **Slide Colliders Invisibles (`Friction = 0`):**
   * En paredes de roca natural, casas del pueblo, palmeras o bordes de cuevas, envuelve los obstáculos con un *Collider* continuo y liso con `Dynamic Friction = 0` y `Static Friction = 0`. Si el jugador derrapa demasiado ancho contra una pared de roca irregular, el kart se desliza suavemente pegado a la pared sin perder el *momentum*.
3. **Diferenciación Sensorial por Superficie (Unity Feedback):**
   * El script del kart debe detectar el material o tag del suelo (o el canal de Vertex Color) para cambiar en tiempo real:
     * **Partículas de las ruedas:** Polvo en tierra/arena, chispas en roca/metal, copos blancos en nieve, salpicaduras en agua poco profunda.
     * **Audio de rodadura:** Crujido de tablas en puentes de madera, roce seco en arena, eco en cuevas.

---

# Instrucciones de Acción para el Asistente
Cuando el usuario pida diseñar, transformar o programar un mapa para **Kart Wars**:
1. **Elimina el "Efecto Autopista":** Sustituye al menos el **65% del asfalto genérico** por superficies naturales u orgánicas acordes al bioma (nieve, arena, ceniza volcánica, roca, madera, arroyos) y explica cómo guiar la vista del jugador sin usar barandillas de carretera.
2. **Garantiza el ADN de Kart Wars:** Define claramente la ubicación de la **Línea de Meta**, la geometría de entrada/salida de la **Sección de Pits**, la secuencia de **Saltarinas**, los **3 Atajos** y los **Peligros Animados**.
3. **Entrega Soluciones de Tech Art Listas:** Si pide implementación en Blender o Unity, proporciona la lógica de *Geometry Nodes* para esculpir senderos orgánicos sobre el terreno, el *Shader* por Vertex Colors para mezclar arena/nieve/roca sin cortes bruscos y los scripts de C# para físicas de saltarinas y superficies.