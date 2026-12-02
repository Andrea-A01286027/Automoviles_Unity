using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using UnityEngine;

[Serializable]
public class VehicleData
{
    public int id;
    public float f;
    public float c;
    public int df;
    public int dc;
    public int est;
}

[Serializable]
public class TrafficLightData
{
    public int id;
    public float f;
    public float c;
    public int color; // 1 = verde, 2 = amarillo, 3 = rojo
}

[Serializable]
public class SimFrameData
{
    public int t;
    public VehicleData[] vehiculos;
    public TrafficLightData[] semaforos;
}

public class TCPIPServerAsync : MonoBehaviour
{
    public string ipAddress = "127.0.0.1";
    public int port = 1101;
    public int gridRows = 80;

    public GameObject vehiclePrefab;
    public GameObject trafficLightPrefab;

    private Thread socketThread;
    private volatile bool keepReading = false;
    private volatile bool isRunning = true;
    private Socket listener;
    private Socket handler;

    // Cola simple para pasar mensajes del hilo del socket al Update de Unity
    private Queue<string> mensajes = new Queue<string>();
    private object candado = new object();

    private Dictionary<int, GameObject> autos = new Dictionary<int, GameObject>();
    private Dictionary<int, Renderer> semaforos = new Dictionary<int, Renderer>();

    void Start()
    {
        Application.runInBackground = true;
        startServer();
    }

    void startServer()
    {
        socketThread = new Thread(networkCode);
        socketThread.IsBackground = true;
        socketThread.Start();
    }

    void networkCode()
    {
        byte[] bytes = new byte[4096];
        IPAddress ipAdr = IPAddress.Parse(ipAddress);
        IPEndPoint localEndPoint = new IPEndPoint(ipAdr, port);

        listener = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        listener.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);

        try
        {
            listener.Bind(localEndPoint);
            listener.Listen(10);

            while (isRunning)
            {
                keepReading = true;
                Debug.Log("Waiting for Connection on " + ipAddress + ":" + port);

                handler = listener.Accept();
                Debug.Log("Client Connected");

                byte[] sendBytes = Encoding.ASCII.GetBytes("I will send key");
                handler.Send(sendBytes);

                string data = "";

                while (keepReading && isRunning)
                {
                    int bytesRec = handler.Receive(bytes);
                    if (bytesRec <= 0)
                    {
                        keepReading = false;
                        break;
                    }

                    data += Encoding.ASCII.GetString(bytes, 0, bytesRec);

                    // Sacar cada mensaje completo terminado en <EOF>
                    int eofIndex = data.IndexOf("<EOF>");
                    while (eofIndex > -1)
                    {
                        string msg = data.Substring(0, eofIndex);
                        data = data.Substring(eofIndex + 5);

                        if (msg.Length > 0)
                        {
                            lock (candado)
                            {
                                mensajes.Enqueue(msg);
                            }
                        }

                        eofIndex = data.IndexOf("<EOF>");
                    }
                }

                if (handler != null && handler.Connected)
                {
                    handler.Shutdown(SocketShutdown.Both);
                    handler.Close();
                }
            }
        }
        catch (Exception e)
        {
            if (isRunning)
            {
                Debug.LogWarning("Socket error: " + e.Message);
            }
        }
    }

    void Update()
    {
        // Procesar todos los mensajes que llegaron en este frame
        while (true)
        {
            string json = null;
            lock (candado)
            {
                if (mensajes.Count > 0)
                {
                    json = mensajes.Dequeue();
                }
            }

            if (json == null)
            {
                break;
            }

            ActualizarEscena(json);
        }
    }

    Vector3 GridToWorld(float fila, float col, float y)
    {
        return new Vector3(col, y, gridRows - fila);
    }

    void ActualizarEscena(string json)
    {
        SimFrameData frame = JsonUtility.FromJson<SimFrameData>(json);
        if (frame == null) return;

        // 1. Crear o mover vehiculos activos
        List<int> activos = new List<int>();

        if (frame.vehiculos != null)
        {
            foreach (VehicleData v in frame.vehiculos)
            {
                activos.Add(v.id);

                Vector3 pos = GridToWorld(v.f, v.c, 0.35f);
                Vector3 dir = new Vector3(v.dc, 0f, -v.df);
                Quaternion rot = Quaternion.identity;
                if (dir != Vector3.zero)
                {
                    rot = Quaternion.LookRotation(dir);
                }

                if (!autos.ContainsKey(v.id))
                {
                    GameObject nuevo;
                    if (vehiclePrefab != null)
                    {
                        nuevo = Instantiate(vehiclePrefab, pos, rot);
                    }
                    else
                    {
                        nuevo = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        nuevo.transform.localScale = new Vector3(0.7f, 0.5f, 0.9f);
                        nuevo.GetComponent<Renderer>().material.color = new Color(0.15f, 0.49f, 0.88f);
                    }
                    nuevo.name = "Vehicle_" + v.id;
                    autos[v.id] = nuevo;
                }

                autos[v.id].transform.position = pos;
                autos[v.id].transform.rotation = rot;
            }
        }

        // Borrar vehiculos que ya salieron del mapa
        List<int> porBorrar = new List<int>();
        foreach (int id in autos.Keys)
        {
            if (!activos.Contains(id))
            {
                porBorrar.Add(id);
            }
        }
        foreach (int id in porBorrar)
        {
            Destroy(autos[id]);
            autos.Remove(id);
        }

        // 2. Crear o actualizar semaforos
        if (frame.semaforos != null)
        {
            foreach (TrafficLightData s in frame.semaforos)
            {
                if (!semaforos.ContainsKey(s.id))
                {
                    Vector3 pos = GridToWorld(s.f, s.c, 1.2f);
                    GameObject semObj;
                    if (trafficLightPrefab != null)
                    {
                        semObj = Instantiate(trafficLightPrefab, pos, Quaternion.identity);
                    }
                    else
                    {
                        semObj = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                        semObj.transform.position = pos;
                        semObj.transform.localScale = new Vector3(0.8f, 0.8f, 0.8f);
                    }
                    semObj.name = "Semaforo_" + s.id;
                    semaforos[s.id] = semObj.GetComponent<Renderer>();
                }

                Renderer rend = semaforos[s.id];
                if (rend != null)
                {
                    if (s.color == 1) rend.material.color = Color.green;
                    else if (s.color == 2) rend.material.color = Color.yellow;
                    else rend.material.color = Color.red;
                }
            }
        }
    }

    void stopServer()
    {
        isRunning = false;
        keepReading = false;

        if (listener != null) listener.Close();
        if (handler != null) handler.Close();

        if (socketThread != null && socketThread.IsAlive)
        {
            socketThread.Abort();
        }
    }

    void OnDisable()
    {
        stopServer();
    }

    void OnApplicationQuit()
    {
        stopServer();
    }
}
