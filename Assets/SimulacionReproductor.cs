using System;
using System.Collections.Generic;
using UnityEngine;

// Formato del JSON: {"frames":[{"step":1,"autos":[...],"semaforos":[...],"controladores":[...]}, ...]}
[Serializable]
public class AutoData
{
    public int id;
    public int row;
    public int col;
    public int estado;   // 1 = en movimiento, 2 = detenido
    public int dirRow;
    public int dirCol;
}

[Serializable]
public class SemaforoData
{
    public int id;
    public float row;
    public float col;
    public int color;    // 1 = verde, 2 = amarillo, 3 = rojo
}

[Serializable]
public class ControladorData
{
    public string nombre;
    public int green1;
    public int green2;
}

[Serializable]
public class FrameData
{
    public int step;
    public List<AutoData> autos;
    public List<SemaforoData> semaforos;
    public List<ControladorData> controladores;
}

[Serializable]
public class SimulacionData
{
    public List<FrameData> frames;
}

public class AutoVista
{
    public Transform t;
    public Vector3 destino;
    public float vel;
}

// Una calle como rectangulo de celdas (inclusive)
public class CalleDef
{
    public int f0, f1, c0, c1;
    public bool vertical;

    public CalleDef(int f0, int f1, int c0, int c1, bool vertical)
    {
        this.f0 = f0;
        this.f1 = f1;
        this.c0 = c0;
        this.c1 = c1;
        this.vertical = vertical;
    }
}

public class SimulacionReproductor : MonoBehaviour
{
    public TextAsset archivoJson;           // arrastra aqui simulacion.json
    public float segundosPorPaso = 0.2f;    // duracion de cada paso de la simulacion
    public bool repetir = true;
    public bool configurarCamara = true;

    [Header("Calles")]
    public GameObject prefabCalleRecta;     // tramo recto de calle (opcional)
    public GameObject prefabCruce;          // cruce de 4 caminos (opcional)
    public float largoTramo = 4f;           // largo aproximado de cada tramo (celdas)
    public float giroCalle = 0f;            // si el largo de tu prefab va en el eje X: 90
    public float giroCruce = 0f;            // giro del prefab de cruce: 90, 180, 270
    public float grosorMax = 0.15f;         // altura maxima de la calle (evita bordes muy altos)
    public float ajusteAlturaAutos = 0f;    // sube o baja los autos si se hunden o flotan

    [Header("Autos")]
    public GameObject[] prefabsAutos;       // arrastra aqui tus prefabs de coches
    public float largoAuto = 0.9f;          // largo del coche en celdas (1 celda = 1 unidad)
    public float giroModelo = 0f;           // si tus modelos miran de lado: 90, -90 o 180
    public bool colorearPorEstado = false;  // tinte azul/naranja segun se mueva o este detenido

    [Header("Semaforos")]
    public GameObject prefabSemaforo;       // modelo cosmetico (opcional), va debajo de la bolita
    public float alturaSemaforo = 1.5f;     // altura del modelo en unidades
    public float giroSemaforo = 0f;         // giro del modelo sobre su eje vertical
    public float tamanoBola = 1.2f;         // diametro de la bolita de color

    [Header("Edificios")]
    public bool generarEdificios = true;
    public GameObject[] prefabsEdificios;   // arrastra aqui tus prefabs de edificios
    public int semilla = 1;                 // misma semilla = mismo reparto
    public float tamanoLote = 7f;           // tamano aproximado de cada lote (celdas)
    public float separacion = 1f;           // espacio entre edificios vecinos
    public float margenCalle = 1.5f;        // espacio libre entre la calle y los edificios
    public float alturaMax = 8f;            // altura maxima (1 unidad = unos 4 m)
    [Range(0f, 1f)]
    public float probLote = 0.9f;           // probabilidad de que un lote tenga edificio
    public bool orientarHaciaCalle = true;  // la fachada mira a la calle mas cercana
    public float giroEdificio = 0f;         // si el frente del modelo no es +Z: 90, -90 o 180
    public bool girarAleatorio = false;     // solo se usa si orientarHaciaCalle esta apagado

    private SimulacionData datos;
    private int indice = -1;
    private float reloj = 0f;
    private bool pausado = false;

    private Dictionary<int, AutoVista> autos = new Dictionary<int, AutoVista>();
    private Dictionary<int, GameObject> semaforos = new Dictionary<int, GameObject>();
    private GameObject padreSemaforos;
    private FrameData frameActual = null;

    private float alturaSuelo = 0.05f;      // altura de la superficie de la calle
    private bool alturaDefinida = false;

    private Color colorCalle = new Color(0.54f, 0.51f, 0.49f);
    private Color colorAuto = new Color(0.15f, 0.5f, 0.95f);
    private Color colorAutoDetenido = new Color(1f, 0.55f, 0.1f);

    // (fila, columna) de la cuadricula -> posicion en Unity (1 celda = 1 unidad)
    Vector3 Pos(float fila, float col, float altura)
    {
        return new Vector3(col, altura, -fila);
    }

    void Start()
    {
        padreSemaforos = new GameObject("Semaforos");

        CrearMapa();
        CrearEdificios();

        if (configurarCamara)
        {
            Camera cam = Camera.main;
            if (cam != null)
            {
                cam.orthographic = true;
                cam.orthographicSize = 45f;
                cam.transform.position = new Vector3(49.5f, 80f, -39.5f);
                cam.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.1f, 0.1f, 0.1f);
            }
        }

        if (archivoJson == null)
        {
            Debug.LogError("Falta arrastrar simulacion.json al campo Archivo Json");
            return;
        }

        datos = JsonUtility.FromJson<SimulacionData>(archivoJson.text);
        if (datos == null || datos.frames == null || datos.frames.Count == 0)
        {
            Debug.LogError("El JSON no tiene frames");
            datos = null;
            return;
        }
        Debug.Log("Simulacion cargada: " + datos.frames.Count + " pasos");
    }

    void Update()
    {
        if (datos == null) return;

        if (!pausado)
        {
            reloj += Time.deltaTime;
            while (reloj >= segundosPorPaso)
            {
                reloj -= segundosPorPaso;
                Avanzar();
            }
        }

        // Cada auto llega a su celda justo cuando termina el paso
        foreach (AutoVista a in autos.Values)
        {
            a.t.position = Vector3.MoveTowards(a.t.position, a.destino, a.vel * Time.deltaTime);
        }
    }

    void Avanzar()
    {
        indice++;
        if (indice >= datos.frames.Count)
        {
            if (repetir)
            {
                LimpiarAutos();
                indice = 0;
            }
            else
            {
                indice = datos.frames.Count - 1;
                pausado = true;
                return;
            }
        }
        frameActual = datos.frames[indice];
        Aplicar(frameActual);
    }

    void LimpiarAutos()
    {
        foreach (AutoVista a in autos.Values) Destroy(a.t.gameObject);
        autos.Clear();
    }

    void Aplicar(FrameData frame)
    {
        // ---- Autos ----
        HashSet<int> idsActuales = new HashSet<int>();

        if (frame.autos != null)
        {
            foreach (AutoData d in frame.autos)
            {
                idsActuales.Add(d.id);
                Vector3 destino = Pos(d.row, d.col, alturaSuelo + ajusteAlturaAutos);

                if (!autos.ContainsKey(d.id))
                {
                    GameObject go = CrearAuto(destino, "Auto_" + d.id);
                    AutoVista nueva = new AutoVista();
                    nueva.t = go.transform;
                    autos[d.id] = nueva;
                }

                AutoVista auto = autos[d.id];
                auto.vel = Vector3.Distance(auto.t.position, destino) / segundosPorPaso;
                auto.destino = destino;

                // Rotar el auto hacia donde va
                Vector3 dir = new Vector3(d.dirCol, 0f, -d.dirRow);
                if (dir != Vector3.zero)
                {
                    auto.t.rotation = Quaternion.LookRotation(dir);
                }

                // Opcional: tinte azul = avanza, naranja = detenido
                if (colorearPorEstado)
                {
                    Color color = (d.estado == 2) ? colorAutoDetenido : colorAuto;
                    foreach (Renderer r in auto.t.GetComponentsInChildren<Renderer>())
                    {
                        r.material.color = color;
                    }
                }
            }
        }

        // Quitar los autos que ya no aparecen en este paso
        List<int> borrar = new List<int>();
        foreach (int id in autos.Keys)
        {
            if (!idsActuales.Contains(id)) borrar.Add(id);
        }
        foreach (int id in borrar)
        {
            Destroy(autos[id].t.gameObject);
            autos.Remove(id);
        }

        // ---- Semaforos ----
        if (frame.semaforos != null)
        {
            foreach (SemaforoData s in frame.semaforos)
            {
                if (!semaforos.ContainsKey(s.id))
                {
                    float radio = tamanoBola / 2f;
                    float alturaBola = 1f;

                    // Modelo cosmetico debajo; la bolita se sube para quedar encima
                    if (prefabSemaforo != null)
                    {
                        CrearModeloSemaforo(Pos(s.row, s.col, 0f), "Semaforo_modelo_" + s.id);
                        alturaBola = alturaSemaforo + radio;
                    }

                    GameObject go = Crear(PrimitiveType.Sphere, Pos(s.row, s.col, alturaBola),
                                          new Vector3(tamanoBola, tamanoBola, tamanoBola), Color.red,
                                          "Semaforo_" + s.id, padreSemaforos.transform);
                    semaforos[s.id] = go;
                }

                Color color = Color.red;
                if (s.color == 1) color = Color.green;
                if (s.color == 2) color = Color.yellow;
                semaforos[s.id].GetComponent<Renderer>().material.color = color;
            }
        }
    }

    void OnGUI()
    {
        if (frameActual == null)
        {
            GUI.Label(new Rect(10, 10, 600, 25), "Cargando simulacion...");
            return;
        }

        string texto = "Paso: " + frameActual.step + " / " + datos.frames.Count + " | Autos: " + autos.Count + "\n";
        if (frameActual.controladores != null)
        {
            foreach (ControladorData c in frameActual.controladores)
            {
                texto += c.nombre + "  Verde G1: " + c.green1 + " s | G2: " + c.green2 + " s\n";
            }
        }
        GUI.Label(new Rect(10, 10, 600, 120), texto);

        if (GUI.Button(new Rect(10, 130, 100, 30), pausado ? "Reanudar" : "Pausar"))
        {
            pausado = !pausado;
        }
        if (GUI.Button(new Rect(120, 130, 100, 30), "Reiniciar"))
        {
            LimpiarAutos();
            indice = -1;
            reloj = 0f;
            pausado = false;
        }
    }

    // ------------------------------------------------------------
    // AUTOS
    // ------------------------------------------------------------

    // Crea un auto con un prefab al azar. La raiz queda en el centro de la celda,
    // a ras de suelo, y el modelo se escala y se centra dentro de ella.
    GameObject CrearAuto(Vector3 posicion, string nombre)
    {
        GameObject raiz = new GameObject(nombre);
        raiz.transform.position = posicion;

        GameObject prefab = null;
        if (prefabsAutos != null && prefabsAutos.Length > 0)
        {
            prefab = prefabsAutos[UnityEngine.Random.Range(0, prefabsAutos.Length)];
        }

        // Sin prefabs: cubo como antes
        if (prefab == null)
        {
            GameObject cubo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cubo.transform.SetParent(raiz.transform);
            cubo.transform.localPosition = new Vector3(0f, 0.25f, 0f);
            cubo.transform.localScale = new Vector3(0.5f, 0.5f, 0.9f);
            Destroy(cubo.GetComponent<Collider>());
            return raiz;
        }

        GameObject modelo = Instantiate(prefab, raiz.transform);
        modelo.transform.localPosition = Vector3.zero;
        modelo.transform.localRotation = Quaternion.Euler(0f, giroModelo, 0f);

        // El movimiento lo controla el script, asi que fuera fisica
        foreach (Collider c in modelo.GetComponentsInChildren<Collider>()) Destroy(c);
        foreach (Rigidbody rb in modelo.GetComponentsInChildren<Rigidbody>()) Destroy(rb);

        Renderer[] rs = modelo.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return raiz;

        // Escalar para que el largo (eje Z) sea largoAuto
        Bounds b = CalcularBounds(rs);
        if (b.size.z > 0.0001f)
        {
            modelo.transform.localScale *= largoAuto / b.size.z;
        }

        // Centrar en X/Z y apoyar la base en el suelo
        b = CalcularBounds(modelo.GetComponentsInChildren<Renderer>());
        Vector3 ajuste = new Vector3(b.center.x - posicion.x, b.min.y - posicion.y, b.center.z - posicion.z);
        modelo.transform.position -= ajuste;

        return raiz;
    }

    Bounds CalcularBounds(Renderer[] rs)
    {
        Bounds b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        return b;
    }

    // ------------------------------------------------------------
    // SEMAFOROS: modelo cosmetico debajo de la bolita de color
    // ------------------------------------------------------------
    void CrearModeloSemaforo(Vector3 posicion, string nombre)
    {
        GameObject m = Instantiate(prefabSemaforo, padreSemaforos.transform);
        m.name = nombre;
        m.transform.position = Vector3.zero;
        m.transform.rotation = Quaternion.Euler(0f, giroSemaforo, 0f);

        // Es solo decoracion: sin fisica
        foreach (Collider c in m.GetComponentsInChildren<Collider>()) Destroy(c);
        foreach (Rigidbody rb in m.GetComponentsInChildren<Rigidbody>()) Destroy(rb);

        Renderer[] rs = m.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return;

        // Escalar para que mida alturaSemaforo
        Bounds b = CalcularBounds(rs);
        if (b.size.y > 0.0001f)
        {
            m.transform.localScale *= alturaSemaforo / b.size.y;
        }

        // Centrar en X/Z y apoyar la base en el suelo
        b = CalcularBounds(m.GetComponentsInChildren<Renderer>());
        m.transform.position += new Vector3(posicion.x - b.center.x, -b.min.y, posicion.z - b.center.z);
    }

    // ------------------------------------------------------------
    // EDIFICIOS: rellena las manzanas libres entre calles
    // ------------------------------------------------------------
    void CrearEdificios()
    {
        if (!generarEdificios || prefabsEdificios == null || prefabsEdificios.Length == 0) return;

        GameObject padre = new GameObject("Edificios");
        System.Random rng = new System.Random(semilla);

        // { filaMin, filaMax, colMin, colMax } en celdas (inclusive) de cada manzana libre
        int[][] manzanas = new int[][]
        {
            new int[] { 0, 17, 0, 17 },     // noroeste
            new int[] { 0, 17, 22, 57 },    // norte, entre Andrea y Juan Pablo
            new int[] { 0, 17, 60, 99 },    // noreste
            new int[] { 22, 57, 0, 17 },    // oeste
            new int[] { 22, 57, 22, 49 },   // centro
            new int[] { 22, 65, 52, 73 },   // entre las calles de Mafer
            new int[] { 22, 79, 76, 99 },   // este
            new int[] { 62, 79, 0, 17 },    // suroeste
            new int[] { 62, 79, 40, 49 },   // junto a Kiel (la diagonal)
            new int[] { 68, 74, 52, 73 }    // entre los dos tramos horizontales de Mafer
        };

        foreach (int[] m in manzanas)
        {
            // Limites de la manzana en coordenadas de Unity, con margen de calle
            float xMin = m[2] - 0.5f + margenCalle;
            float xMax = m[3] + 0.5f - margenCalle;
            float zMax = -(m[0] - 0.5f) - margenCalle;
            float zMin = -(m[1] + 0.5f) + margenCalle;
            float ancho = xMax - xMin;
            float fondo = zMax - zMin;
            if (ancho < 1f || fondo < 1f) continue;

            int nx = Mathf.Max(1, Mathf.FloorToInt(ancho / tamanoLote));
            int nz = Mathf.Max(1, Mathf.FloorToInt(fondo / tamanoLote));
            float loteX = ancho / nx;
            float loteZ = fondo / nz;

            for (int i = 0; i < nx; i++)
            {
                for (int j = 0; j < nz; j++)
                {
                    if (rng.NextDouble() > probLote) continue;   // lote vacio

                    Vector3 centro = new Vector3(xMin + (i + 0.5f) * loteX, 0f, zMin + (j + 0.5f) * loteZ);

                    // Borde de la manzana mas cercano = calle hacia la que mira la fachada
                    float dIzq = centro.x - xMin;
                    float dDer = xMax - centro.x;
                    float dSur = centro.z - zMin;
                    float dNorte = zMax - centro.z;
                    float minimo = Mathf.Min(Mathf.Min(dIzq, dDer), Mathf.Min(dSur, dNorte));

                    Vector3 haciaCalle = Vector3.forward;
                    if (minimo == dIzq) haciaCalle = Vector3.left;
                    else if (minimo == dDer) haciaCalle = Vector3.right;
                    else if (minimo == dSur) haciaCalle = Vector3.back;

                    ColocarEdificio(padre.transform, centro, loteX - separacion, loteZ - separacion, haciaCalle, rng);
                }
            }
        }
    }

    // Pone un prefab al azar centrado en el lote, escalado para que quepa
    void ColocarEdificio(Transform padre, Vector3 centro, float maxX, float maxZ, Vector3 haciaCalle, System.Random rng)
    {
        GameObject prefab = prefabsEdificios[rng.Next(prefabsEdificios.Length)];
        if (prefab == null) return;

        GameObject e = Instantiate(prefab, padre);
        e.transform.position = Vector3.zero;

        float giro = giroEdificio;
        if (orientarHaciaCalle) giro += Mathf.Atan2(haciaCalle.x, haciaCalle.z) * Mathf.Rad2Deg;
        else if (girarAleatorio) giro += 90f * rng.Next(4);
        e.transform.rotation = Quaternion.Euler(0f, giro, 0f);

        Renderer[] rs = e.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) { Destroy(e); return; }

        // Escala uniforme: cabe en el lote y no pasa de la altura maxima
        Bounds b = CalcularBounds(rs);
        float s = Mathf.Min(maxX / Mathf.Max(b.size.x, 0.001f), maxZ / Mathf.Max(b.size.z, 0.001f));
        if (alturaMax > 0f) s = Mathf.Min(s, alturaMax / Mathf.Max(b.size.y, 0.001f));
        e.transform.localScale *= s;

        // Centrar en el lote y apoyar la base en el suelo
        b = CalcularBounds(e.GetComponentsInChildren<Renderer>());
        e.transform.position += new Vector3(centro.x - b.center.x, -b.min.y, centro.z - b.center.z);
    }

    // ------------------------------------------------------------
    // MAPA
    // ------------------------------------------------------------
    void CrearMapa()
    {
        Crear(PrimitiveType.Cube, Pos(39.5f, 49.5f, -0.1f), new Vector3(100f, 0.1f, 80f),
              new Color(0.2f, 0.3f, 0.2f), "Suelo", null);

        GameObject padreCalles = new GameObject("Calles");

        if (prefabCalleRecta != null) CrearCallesConPrefabs(padreCalles.transform);
        else CrearCallesBasicas(padreCalles.transform);
    }

    // Calles con cubos simples (cuando no hay prefab de calle)
    void CrearCallesBasicas(Transform padre)
    {
        // { columna, fila, ancho, alto } de la esquina superior izquierda
        float[][] calles = new float[][]
        {
            // Cruce Jaime
            new float[] { 17.5f, 39.5f, 4f, 40f },
            new float[] { -0.5f, 57.5f, 40f, 4f },
            // Cruce Mafer
            new float[] { 49.5f, 39.5f, 2f, 40f },
            new float[] { 39.5f, 57.5f, 12f, 4f },
            new float[] { 73.5f, 39.5f, 2f, 40f },
            new float[] { 51.5f, 65.5f, 22f, 2f },
            new float[] { 51.5f, 74.5f, 22f, 2f },
            // Cruce Juan Pablo
            new float[] { 49.5f, 21.5f, 2f, 40f },
            new float[] { 39.5f, 17.5f, 60f, 4f },
            new float[] { 73.5f, 21.5f, 2f, 40f },
            new float[] { 57.5f, -18.5f, 2f, 40f },
            // Cruce Andrea
            new float[] { -0.5f, 17.5f, 40f, 4f },
            new float[] { 17.5f, -0.5f, 4f, 40f }
        };

        foreach (float[] c in calles)
        {
            float centroCol = c[0] + c[2] / 2f;
            float centroFila = c[1] + c[3] / 2f;
            Crear(PrimitiveType.Cube, Pos(centroFila, centroCol, 0f), new Vector3(c[2], 0.1f, c[3]),
                  colorCalle, "Calle", padre);
        }

        // Calle Kiel (diagonal)
        GameObject kiel = Crear(PrimitiveType.Cube, Pos(72f, 29f, 0f), new Vector3(2.12f, 0.1f, 23.33f),
                                colorCalle, "Calle Kiel", padre);
        kiel.transform.rotation = Quaternion.LookRotation(new Vector3(1f, 0f, -1f));
    }

    // Calles con tus prefabs: tramos rectos entre cruces + cruces + Kiel
    void CrearCallesConPrefabs(Transform padre)
    {
        // Calles como rectangulos de celdas: (fila0, fila1, col0, col1, vertical)
        CalleDef[] calles = new CalleDef[]
        {
            new CalleDef(0, 79, 18, 21, true),    // vertical izquierda (Andrea y Jaime)
            new CalleDef(18, 79, 50, 51, true),   // Mafer izquierda
            new CalleDef(18, 79, 74, 75, true),   // Mafer derecha
            new CalleDef(0, 21, 58, 59, true),    // Juan Pablo norte
            new CalleDef(18, 21, 0, 99, false),   // horizontal norte
            new CalleDef(58, 61, 0, 51, false),   // horizontal Jaime
            new CalleDef(66, 67, 50, 75, false),  // Mafer superior
            new CalleDef(75, 76, 50, 75, false)   // Mafer inferior
        };

        // 1) Tramos rectos: cada calle menos las zonas donde cruza otra
        foreach (CalleDef calle in calles)
        {
            List<int[]> huecos = new List<int[]>();
            foreach (CalleDef otra in calles)
            {
                if (otra.vertical == calle.vertical) continue;

                int f0 = Mathf.Max(calle.f0, otra.f0);
                int f1 = Mathf.Min(calle.f1, otra.f1);
                int c0 = Mathf.Max(calle.c0, otra.c0);
                int c1 = Mathf.Min(calle.c1, otra.c1);
                if (f0 > f1 || c0 > c1) continue;

                if (calle.vertical) huecos.Add(new int[] { f0, f1 });
                else huecos.Add(new int[] { c0, c1 });
            }
            huecos.Sort((a, b) => a[0].CompareTo(b[0]));

            int inicio = calle.vertical ? calle.f0 : calle.c0;
            int fin = calle.vertical ? calle.f1 : calle.c1;
            int cursor = inicio;
            foreach (int[] hueco in huecos)
            {
                if (hueco[0] > cursor) Tramo(calle, cursor, hueco[0] - 1, padre);
                cursor = Mathf.Max(cursor, hueco[1] + 1);
            }
            if (cursor <= fin) Tramo(calle, cursor, fin, padre);
        }

        // 2) Cruces: prefab en los de 4 caminos, asfalto plano en T y esquinas
        foreach (CalleDef ver in calles)
        {
            if (!ver.vertical) continue;
            foreach (CalleDef hor in calles)
            {
                if (hor.vertical) continue;

                int f0 = Mathf.Max(ver.f0, hor.f0);
                int f1 = Mathf.Min(ver.f1, hor.f1);
                int c0 = Mathf.Max(ver.c0, hor.c0);
                int c1 = Mathf.Min(ver.c1, hor.c1);
                if (f0 > f1 || c0 > c1) continue;

                Vector3 centro = new Vector3((c0 + c1) / 2f, 0f, -(f0 + f1) / 2f);
                float anchoX = c1 - c0 + 1;
                float largoZ = f1 - f0 + 1;

                bool cuatroCaminos = ver.f0 < f0 && ver.f1 > f1 && hor.c0 < c0 && hor.c1 > c1;
                if (cuatroCaminos && prefabCruce != null)
                {
                    ColocarPieza(prefabCruce, padre, centro, anchoX, largoZ, Quaternion.identity, giroCruce, 0f);
                }
                else
                {
                    Crear(PrimitiveType.Cube, new Vector3(centro.x, alturaSuelo / 2f, centro.z),
                          new Vector3(anchoX, alturaSuelo, largoZ), colorCalle, "Union", padre);
                }
            }
        }

        // 3) Kiel (diagonal): mismos tramos rectos, girados 45 grados
        Vector3 dirKiel = new Vector3(1f, 0f, -1f);
        Quaternion rotKiel = Quaternion.LookRotation(dirKiel);
        Vector3 u = dirKiel.normalized;
        float largoKiel = 23.33f;
        float anchoKiel = 2.12f;
        Vector3 centroKiel = Pos(72f, 29f, 0f);
        int nKiel = Mathf.Max(1, Mathf.RoundToInt(largoKiel / largoTramo));
        float pasoKiel = largoKiel / nKiel;
        for (int k = 0; k < nKiel; k++)
        {
            Vector3 c = centroKiel + u * (-largoKiel / 2f + (k + 0.5f) * pasoKiel);
            // +0.01 en Y para que no parpadee donde se traslapa con la vertical
            ColocarPieza(prefabCalleRecta, padre, c, anchoKiel, pasoKiel, rotKiel, giroCalle, 0.01f);
        }
    }

    // Llena un tramo de calle (de celda "desde" a "hasta") con copias del prefab recto
    void Tramo(CalleDef calle, int desde, int hasta, Transform padre)
    {
        int largo = hasta - desde + 1;
        int n = Mathf.Max(1, Mathf.RoundToInt(largo / largoTramo));
        float paso = (float)largo / n;

        for (int k = 0; k < n; k++)
        {
            Vector3 centro;
            float ancho;
            Quaternion rot;

            if (calle.vertical)
            {
                ancho = calle.c1 - calle.c0 + 1;
                float zTop = -(desde - 0.5f);
                centro = new Vector3((calle.c0 + calle.c1) / 2f, 0f, zTop - (k + 0.5f) * paso);
                rot = Quaternion.identity;
            }
            else
            {
                ancho = calle.f1 - calle.f0 + 1;
                float xIzq = desde - 0.5f;
                centro = new Vector3(xIzq + (k + 0.5f) * paso, 0f, -(calle.f0 + calle.f1) / 2f);
                rot = Quaternion.Euler(0f, 90f, 0f);
            }

            float altura = ColocarPieza(prefabCalleRecta, padre, centro, ancho, paso, rot, giroCalle, 0f);
            if (altura >= 0f && !alturaDefinida)
            {
                alturaSuelo = Mathf.Max(altura, 0.02f);   // los autos se apoyan sobre esta altura
                alturaDefinida = true;
            }
        }
    }

    // Pone un prefab de calle estirado a anchoX (ancho) x largoZ (largo), con la base en y = yExtra.
    // Devuelve la altura final de la pieza, o -1 si el prefab no tiene malla.
    float ColocarPieza(GameObject prefab, Transform padre, Vector3 centro, float anchoX, float largoZ,
                       Quaternion rotRaiz, float giroPrefab, float yExtra)
    {
        GameObject raiz = new GameObject(prefab.name);
        raiz.transform.SetParent(padre, false);

        GameObject modelo = Instantiate(prefab, raiz.transform);
        modelo.transform.localPosition = Vector3.zero;
        modelo.transform.localRotation = Quaternion.Euler(0f, giroPrefab, 0f);

        foreach (Collider c in modelo.GetComponentsInChildren<Collider>()) Destroy(c);
        foreach (Rigidbody rb in modelo.GetComponentsInChildren<Rigidbody>()) Destroy(rb);

        Renderer[] rs = modelo.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0)
        {
            Destroy(raiz);
            return -1f;
        }

        // Medir el prefab (la raiz esta en el origen sin escala), centrarlo y apoyar su base en y = 0
        Bounds b = CalcularBounds(rs);
        modelo.transform.position -= new Vector3(b.center.x, b.min.y, b.center.z);

        // Estirar: X = ancho de la calle, Z = largo del tramo. En Y se mantiene la proporcion con tope
        float sx = anchoX / Mathf.Max(b.size.x, 0.001f);
        float sz = largoZ / Mathf.Max(b.size.z, 0.001f);
        float sy = Mathf.Min((sx + sz) / 2f, grosorMax / Mathf.Max(b.size.y, 0.001f));

        raiz.transform.localScale = new Vector3(sx, sy, sz);
        raiz.transform.rotation = rotRaiz;
        raiz.transform.position = new Vector3(centro.x, yExtra, centro.z);

        return b.size.y * sy;
    }

    // Crea una figura sencilla (cubo o esfera) sin colision
    GameObject Crear(PrimitiveType tipo, Vector3 posicion, Vector3 escala, Color color, string nombre, Transform padre)
    {
        GameObject go = GameObject.CreatePrimitive(tipo);
        go.name = nombre;
        go.transform.position = posicion;
        go.transform.localScale = escala;
        Destroy(go.GetComponent<Collider>());
        go.GetComponent<Renderer>().material.color = color;
        if (padre != null) go.transform.SetParent(padre, true);
        return go;
    }
}