# Sistema multiagente para el control semafórico inteligente

**TC2008B · Modelación de sistemas multiagentes con gráficas computacionales (Gpo 306)**
Tecnológico de Monterrey · Socio formador: **SEMEX** · Agosto–Diciembre 2026

Simulación de una red de cuatro intersecciones semaforizadas en la que cada controlador aprende, mediante **Q-Learning**, a repartir el tiempo de verde entre sus dos grupos de semáforos a partir del **volumen** y la **ocupación** medidos por sensores vehiculares. La simulación se implementó en Python con **AgentPy** y se visualiza en **Unity**.

## Integrantes

| Nombre | Matrícula |
|---|---|
| Jaime Alonso Vazquez Lozano | A00842025 |
| Juan Pablo Castro Magaña | A00842466 |
| Oscar Sanchez Garcia | A01178771  |
| Miguel Angel Ochoa Gonzalez | A01286717 |
| Maria Fernanda Dingfelder Borbolla | A01739084 |
| Andrea Fernanda Diaz Duran | A01286027 |

## Presentación final

- **Presentación final (incluye videos y gráficas):** [Presentación final – Reto SEMEX Q-Learning](https://canva.link/f56z2pvys8rqcft)

## Link del collab

- **Codigo Collab:** [Google Collab](https://colab.research.google.com/drive/1PVsKLA9gQf9D2iAyc5fYEMmZy-CH8Fmn?usp=sharing)

---

## Descripción de la solución

- **Entorno:** malla de 80 × 100 celdas con cuatro intersecciones; cada paso de simulación equivale a 1 s. Los vehículos entran por seis entradas con probabilidad `p·f` (probabilidad base × factor de demanda) y eligen su dirección al azar en los puntos de giro.
- **Agentes:**
  - *Vehículo*: avanza una celda por paso y se detiene si la celda siguiente está ocupada, si su semáforo está en amarillo o rojo, o si el centro de la intersección tiene 2 o más vehículos.
  - *Sensor*: registra vehículos nuevos, vehículos detenidos, tiempo ocupado y cruces de la línea de alto.
  - *Semáforo*: muestra verde, amarillo o rojo según su controlador.
  - *Controlador*: maneja el ciclo semafórico (verde → amarillo 5 s → todo rojo 2 s, ciclo de 74 s) y cada 3 ciclos (222 s) elige el reparto de verde.
- **Q-Learning:**
  - Estado: `(c1, c2, repartoAnterior)`, donde el nivel de cada grupo es 2 si la ocupación es mayor a 75 %, 1 si el volumen es mayor a 450 veh/h y 0 en otro caso.
  - Acciones: repartos de verde 15/45, 30/30 y 45/15 s.
  - Recompensa: `R = wF·F − wQ·Q − wE·E/C − wC·D − wP·P − wO·O − wV·V` (flujo, filas, espera, cambio de reparto, desbalance, ocupación y volumen).
  - Regla de umbral: si ambos grupos están en nivel 0 se aplica 30/30.
  - Parámetros: α = 0.16, γ = 0.9, ε de 1.0 a 0.01 (−0.05 por episodio), 40 episodios de 1800 s con demanda rotativa.
- **Comparación:** controlador Q-Learning contra tiempos fijos (30/30) en escenarios de demanda baja, alta y desbalanceada.

## Organización del repositorio

```
Automoviles_Unity/
├── README.md
├── Python/
│   ├── RetoQLearning.ipynb        # Simulación, Q-Learning, gráficas y exportación a Unity
│   └── unity_socket_bridge.py     # Envío en tiempo real Python → Unity por socket
├── Assets/
│   ├── autoUnity.unity            # Escena principal: reproduce simulaciones .json
│   ├── Scenes/SampleScene.unity   # Escena con servidor TCP (conexión en tiempo real)
│   ├── SimulacionReproductor.cs   # Lee el .json y anima vehículos y semáforos
│   ├── Scripts/TCPIPServerAsync.cs# Servidor TCP que recibe los pasos desde Python
│   ├── CamaraLibre.cs             # Cámara libre
│   └── simulacion_*.json          # Simulaciones generadas (Q-Learning y tiempos fijos)
├── UnityPackage/                  # Paquete .unitypackage del proyecto
├── Resultados/                    # Gráficas y tablas de resultados
├── Documentos/                    # Reporte final y presentación en PDF
├── Packages/
└── ProjectSettings/
```

## Requisitos

**Python** (3.10+):

```bash
pip install agentpy seaborn numpy matplotlib
```

**Unity:** (Unity 6) o compatible.

## Ejecución del componente computacional

1. Abrir `Python/RetoQLearning.ipynb` en Jupyter.
2. Ejecutar las celdas en orden (*Entorno de ejecución → Ejecutar todas*):
   - **Secciones 2–8:** instalación de dependencias, parámetros, mapa, agentes y modelo.
   - **Sección 9:** entrenamiento de Q-Learning (40 episodios).
   - **Sección 10:** curva de aprendizaje, comparación Q-Learning vs tiempos fijos por escenario y reparto de verde.
   - **Sección 11:** animación de la simulación en matplotlib.
   - **Sección 12:** generación de archivos para Unity.

## Importar y ejecutar en Unity

**Opción A: paquete**
1. Crear un proyecto 3D nuevo en Unity 6.
2. *Assets → Import Package → Custom Package…* y seleccionar el archivo de `UnityPackage/`.
3. Abrir la escena `Assets/autoUnity.unity` y presionar **Play**.

**Opción B: clonar el repositorio**
1. `git clone https://github.com/aangel2000/Automoviles_Unity.git`
2. En Unity Hub: *Add → Add project from disk* y seleccionar la carpeta `Automoviles_Unity`.
3. Abrir `Assets/autoUnity.unity` y presionar **Play**.

## Comunicación entre Python y Unity

1. En el notebook, ejecutar la última celda de la sección 12 (*Simulaciones en .json*). La función `generar_json(...)` corre la simulación con las tablas Q entrenadas y descarga:
   - `simulacion_poco_trafico.json` (probEntrada = 0.03)
   - `simulacion_mucho_trafico.json` (probEntrada = 0.1)
   - `simulacion_desbalanceado.json` (probEntrada = 0.1, demanda asimétrica)

   Con `modoUnity = 0` se generan las mismas simulaciones con tiempos fijos.
2. Copiar los archivos a la carpeta `Assets/` del proyecto.
3. En la escena `autoUnity.unity`, seleccionar el objeto con el componente **SimulacionReproductor** y arrastrar el `.json` deseado al campo **Archivo Json**.
4. Presionar **Play**. El campo *Segundos Por Paso* controla la velocidad de la reproducción.

