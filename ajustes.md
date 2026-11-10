# 🛠️ Plan de Ajustes y Mejoras — Kart Wars

Este documento detalla los errores prioritarios a corregir, los ajustes de jugabilidad y físicas requeridos, las nuevas mecánicas confirmadas y el plan de optimización para **Kart Wars**.

---

## 1. 🌐 Modo Online, Sincronización y Escuderías (Prioridad Crítica)

### 1.1. Sistema de Reconexión de Jugadores
* **Problema actual:** Cuando un jugador sufre una caída de conexión o sale accidentalmente de la partida, el sistema bloquea su reingreso a la sesión en curso.
* **Solución requerida:**
  * Mantener reservado el *slot* del jugador desconectado durante un tiempo de gracia configurable (o hasta que finalice la carrera).
  * Guardar en el estado de la sala su progreso actual (vuelta, último *checkpoint* atravesado, estado de llantas, puntos y escudería).
  * Permitir que el jugador vuelva a unirse a la misma partida retomando su vehículo desde el último *checkpoint* válido.

### 1.2. Crash al Salir al *Main Menu* desde una Partida Online
* **Problema actual:** Cuando un jugador se encuentra en una partida online y selecciona la opción de volver al **Main Menu** (Menú Principal), el juego se bloquea o sufre un *crash* (cierre inesperado).
* **Solución requerida:**
  * Desconectar limpiamente la sesión de red del cliente (cerrar *sockets*, cancelar suscripciones a eventos de red y detener corrutinas/hilos activos de sincronización) **antes** de descargar la escena de la carrera y cargar la escena del *Main Menu*.
  * Validar referencias nulas (*Null Reference Checks*) en los objetos sincronizados (vehículos de otros jugadores, HUD online y *NetworkManager*) durante la transición de escena para evitar que el cliente intente actualizar datos de la partida mientras ya está saliendo al menú.

### 1.3. Sincronización de *Fastest Lap* y Tabla de Puntuaciones
* **Problema actual:** El registro de la vuelta más rápida (*Fastest Lap*) y las tablas de posiciones/puntuaciones muestran valores discrepantes entre los distintos integrantes de la sala.
* **Solución requerida:**
  * Centralizar el cronometraje y el cálculo de posiciones en una única fuente de verdad (Servidor autoritativo o Host de la partida) en lugar de calcularlos de manera independiente en cada cliente.
  * Emitir eventos sincronizados al cruzar la línea de meta y al finalizar la carrera para asegurar que todos los jugadores vean exactamente la misma tabla de clasificación, tiempos de vuelta y ganador del *Fastest Lap*.

### 1.4. Sinergia de Escuderías en Modo Online
* **Mecánica de Equipo:** Aprovechar la pertenencia a una escudería para crear juego cooperativo dentro de la carrera:
  * **Protección de Equipo (Sin Fuego Amigo Global):** Ítems masivos como el **Rayo** no afectan a los compañeros de la misma escudería, o bien los escudos/reparaciones pueden beneficiar levemente al compañero cercano.
  * **Campeonato de Constructores (Puntos de Escudería):** Sumar los puntos individuales de los integrantes de la misma escudería al final de la carrera, otorgando puntos extra al equipo que consiga la **Fastest Lap** y el **Pit Stop más rápido**.

---

## 2. 🏎️ Sistema de Pits (Boxes) y Reparación de Llantas en Pista

### 2.1. Ampliación de la Zona de Pits y Boxes por Escudería
* **Requerimiento:** Agrandar físicamente el carril de boxes (*pit lane*) para facilitar el ingreso y la maniobra sin colisiones accidentales.
* **Boxes personalizados:** Dividir la zona de pits de modo que **cada escudería tenga su propio box asignado** (identificado con los colores y logos de su equipo).

### 2.2. Minijuego Interactivo de Pit Stop (QTE), Equipo de Pits por Escudería y VFX de Reparación
* **Mecánica:** Al detenerse en el box de la escudería, activar un **minijuego corto de combinación de teclas o botones** (estilo *Quick Time Event*), acompañado del **Equipo de Mecánicos 3D con los colores de la escudería** y **VFX Cel-Shading de reparación** (espiral de energía verde/cian, nubes de humo cartoon con chispas de pistola neumática, llaves inglesas 3D flotantes y onda expansiva al salir).
* **Recompensa por habilidad:**
  * **Ejecución rápida y sin errores:** Reduce el tiempo de parada al mínimo, repara las llantas al 100% y otorga un **impulso de velocidad (turbo de salida)** al reincorporarse a la pista.
  * **Ejecución lenta o con fallos:** Parada de duración estándar sin impulso adicional.

### 2.3. Botiquines de Burbuja en la Carretera (Reparación Rápida de Llantas)
* **Mecánica:** Hacer que aparezcan (*spawneen*) de forma dinámica en **zonas aleatorias de la carretera** ítems de reparación con forma de **burbujas**.
* **Funcionamiento:**
  * Al pasar sobre una burbuja-botiquín, el vehículo **recupera un porcentaje parcial del estado de sus llantas** en pleno movimiento sin tener que detenerse.
  * Una vez recogida, la burbuja desaparece y vuelve a generarse tras un tiempo (*cooldown*) en otra ubicación aleatoria válida del trazado.
  * Esto añade una decisión táctica: recoger burbujas en ruta para aguantar un poco más en pista, o entrar a los Pits de la escudería para una reparación total y ganar el turbo del minijuego.

---

## 3. ⚙️ Físicas de Pista, Colisiones, Cámara y Balanceo

### 3.1. Corrección de Quiebres en los Mapas
* **Problema actual:** Existen desniveles o uniones irregulares en la malla de colisión de los circuitos que provocan que los karts salten de forma involuntaria.
* **Solución requerida:** Suavizar los *colliders* del terreno, unificar vértices en las transiciones de segmentos de pista y calibrar la suspensión de las ruedas para absorber micro-irregularidades sin despegar el vehículo del suelo.

### 3.2. Físicas de Colisión por Alcance (Choque Trasero)
* **Problema actual:** Cuando un vehículo choca por detrás a otro, el auto de atrás se frena en seco, penalizando únicamente al que impacta.
* **Solución requerida:** Ajustar la transferencia de momento lineal para que el impacto **frené/desestabilice a ambos vehículos o empuje/afecte al auto de adelante**, tomando en cuenta la velocidad relativa y el peso de cada kart.

### 3.3. Cámara de Vista Trasera (Mirar hacia Atrás)
* **Requerimiento:** Implementar un botón/tecla dedicada para **ver hacia atrás instantáneamente** (y opcionalmente un indicador de alerta trasera).
* **Utilidad en juego:** Permite vigilar a los competidores que intentan chocar por detrás, cubrir la línea de carrera y reaccionar a tiempo ante proyectiles como el **Caparazón Rojo** o el **Cohete**.

### 3.4. Equilibrio de Vehículos (Balance de Estadísticas)
* **Problema actual:** Algunos vehículos son demasiado lentos y quedan fuera de competencia.
* **Solución requerida:** Nivelar las estadísticas base (Velocidad Punta, Aceleración, Peso, Manejo y Resistencia de Llantas) para que ningún auto quede rezagado y todas las escuderías sean competitivas.

---

## 4. 🎁 Ítems y Power-Ups (Estilo Mario Kart)

### 4.1. Gravedad y Físicas en Proyectiles (Caparazones)
* **Problema actual:** Los objetos lanzados como caparazones carecen de gravedad y quedan flotando en el aire si se disparan durante un salto.
* **Solución requerida:** Aplicar gravedad y adherencia a la superficie de la pista para que caigan al suelo inmediatamente y sigan el relieve del circuito.

### 4.2. Rastreo del Caparazón Rojo (Teledirigido)
* **Problema actual:** El caparazón rojo no impacta correctamente.
* **Solución requerida:** Mejorar su lógica de *homing* para que navegue por el centro de la pista y se dirija con precisión hacia el **vehículo rival más cercano por delante**.

### 4.3. Nuevos Ítems Clásicos
* 🚀 **Cohete (estilo *Bullet Bill*):** Transforma o impulsa al jugador a gran velocidad siguiendo automáticamente el trazado de la pista y derribando a los rivales al paso.
* ⚡ **Rayo (*Lightning*):** Impacta a los rivales por delante (excepto compañeros de escudería si aplica la sinergia), reduciendo temporalmente su velocidad y tamaño, y haciéndoles soltar sus ítems.
* ⭐ **Otros potenciadores:** Escudos defensivos, manchas de aceite y turbos múltiples.

### 4.4. Probabilidad de Ítems según Posición (*Dynamic Item Balancing*)
* **Requerimiento:** Ajustar la tabla de probabilidades según la posición en carrera para que **los últimos lugares (especialmente el último) tengan mucha mayor probabilidad de recibir las mejores recompensas** (Cohete, Rayo, Turbo especial), facilitando las remontadas.

---

## 5. 🔊 Audio y Calibración de Volumen

* **Problema actual:** El control de volumen no se calibra de forma progresiva ni uniforme.
* **Solución requerida:**
  * Usar una **escala logarítmica en decibelios** para que el deslizador de volumen regule el sonido de forma natural.
  * Vincular correctamente todas las fuentes de sonido (Música, Motores, Efectos de Ítems/Choques y Ambiente) al mezclador principal y guardar la configuración del jugador.

---

## 6. 🚀 Optimización de Rendimiento y Control de FPS (Sin Perder Calidad Visual)

* **Problema actual:** El juego corre a una cantidad excesiva/descontrolada de FPS o presenta picos de carga, requiriendo optimización para mantener estabilidad total sin sacrificar la calidad gráfica actual.
* **Soluciones técnicas a implementar:**
  1. **Limitador de FPS y V-Sync Configurable:**
     * Establecer un límite de fotogramas por segundo estable (ej. opciones de **60 FPS / 120 FPS / 144 FPS / Ilimitado** y **V-Sync**) para evitar que el juego dispare los FPS innecesariamente en menús o carrera, reduciendo el consumo de GPU/CPU, el sobrecalentamiento y logrando un *frame pacing* fluido.
  2. **Object Pooling (Reciclaje de Objetos en Memoria):**
     * En lugar de instanciar y destruir constantemente caparazones, rayos, partículas de derrape y las **burbujas de reparación de llantas**, reutilizarlos desde un *pool* de memoria para eliminar tirones (*garbage collection spikes*) sin cambiar cómo se ven.
  3. **Occlusion Culling y Frustum Culling:**
     * Dejar de procesar la geometría de partes del circuito o decoraciones que están ocultas detrás de edificios/montañas o fuera de la cámara actual (y optimizar el renderizado al alternar la cámara hacia atrás).
  4. **Optimización de Materiales y *GPU Instancing*:**
     * Activar *GPU Instancing* en elementos repetidos del circuito (árboles, gradas, barreras de neumáticos, bordes de pista y burbujas) y combinar mallas estáticas (*Static Batching*) para reducir los *Draw Calls* manteniendo exactamente las mismas texturas, luces y calidad visual.
