import json
import socket
import time


def conectar_unity(host="127.0.0.1", port=1101):
    """Conecta al TCPIPServerAsync de Unity y lee el saludo inicial."""
    sock = socket.socket(socket.AF_INET, socket.SOCK_STREAM)
    sock.connect((host, port))
    saludo = sock.recv(4096)
    print("Received from server:", saludo.decode("ascii", errors="ignore"))
    return sock


def enviar_estado_step(sock, modelo):
    """Serializa el estado actual de vehiculos y semaforos y lo manda a Unity."""
    vehiculos = []
    for auto in modelo.vehiculos:
        fila, col = auto.pos()
        vehiculos.append({
            "id": int(auto.id),
            "f": float(fila),
            "c": float(col),
            "df": int(auto.dir[0]),
            "dc": int(auto.dir[1]),
            "est": int(auto.estado),
        })

    semaforos = []
    for idx, sem in enumerate(modelo.semaforos):
        semaforos.append({
            "id": idx,
            "f": float(sem.pos[0]),
            "c": float(sem.pos[1]),
            "color": int(sem.colIn),
        })

    payload = json.dumps({
        "t": int(modelo.t),
        "vehiculos": vehiculos,
        "semaforos": semaforos,
    }) + "<EOF>"

    sock.sendall(payload.encode("ascii"))


def correr_en_unity(modelo, step_delay=0.1, seed=None, host="127.0.0.1", port=1101):
    """
    Ejecuta un modelo ya configurado (por ejemplo con tablasQ entrenadas y modo=1)
    enviando cada paso a Unity mediante modelo.run(), sin alterar la logica del modelo
    ni del Q-Learning.
    """
    sock = conectar_unity(host, port)
    original_step = modelo.step

    def step_con_unity():
        original_step()
        enviar_estado_step(sock, modelo)
        if step_delay > 0:
            time.sleep(step_delay)

    modelo.step = step_con_unity
    try:
        if seed is not None:
            modelo.run(seed=seed, display=False)
        else:
            modelo.run(display=False)
    finally:
        modelo.step = original_step
        sock.close()
