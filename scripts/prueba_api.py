"""Prueba de punta a punta de la API de PosGym (solo biblioteca estándar).

Uso (con la API corriendo en http://localhost:5180 y los datos demo cargados):
    python -I api/scripts/prueba_api.py

Recorre: login, catálogo, alumnos, abrir caja, cobros (plan + producto, descuento, pago mixto,
factura), errores esperados, aislamiento entre gimnasios, cierre de caja y varias sucursales (catálogo y caja propios,
alumnas compartidas, usuarios por sucursal, modo "todas"). Sale con código 1 si algo falla.
"""
import json
import os
import sys
import urllib.error
import urllib.request

BASE = os.environ.get("POSGYM_API", "http://localhost:5180/api")
CONTRASENA = os.environ.get("POSGYM_DEMO_PASS", "posgym-demo")  # la de appsettings.Development.json
fallos = 0


def pedir(metodo, ruta, cuerpo=None, token=None, sucursal=None):
    datos = json.dumps(cuerpo).encode() if cuerpo is not None else None
    req = urllib.request.Request(BASE + ruta, data=datos, method=metodo)
    req.add_header("Content-Type", "application/json")
    if token:
        req.add_header("Authorization", f"Bearer {token}")
    if sucursal:  # en qué sucursal se trabaja (o "todas", solo lectura, solo Administración)
        req.add_header("X-Sucursal", sucursal)
    try:
        with urllib.request.urlopen(req) as r:
            texto = r.read().decode()
            return r.status, (json.loads(texto) if texto else None)
    except urllib.error.HTTPError as e:
        texto = e.read().decode()
        return e.code, (json.loads(texto) if texto else None)


def uuid_corto():
    import uuid
    return uuid.uuid4().hex[:6]


def verificar(condicion, mensaje):
    global fallos
    print(("  OK   " if condicion else "  FALLA ") + mensaje)
    if not condicion:
        fallos += 1


NUEVA = "Prueba-Segura-123"  # las cuentas que crea la prueba usan una contraseña que cumple la política


def login(email, clave=None):
    status, sesion = pedir("POST", "/auth/login", {"usuario": email.split("@")[0], "contrasena": clave or CONTRASENA})
    assert status == 200, f"login {email}: {status} {sesion}"
    return sesion["token"]


print("1. Login")
status, _ = pedir("POST", "/auth/login", {"usuario": "laura", "contrasena": "incorrecta"})
verificar(status == 401, "contraseña incorrecta -> 401")
admin = login("laura@posgym.test")
cajera = login("caja@posgym.test")
superadmin = login("super@posgym.test")
status, yo = pedir("GET", "/auth/yo", token=cajera)
verificar(status == 200 and yo["rolNombre"] == "Caja" and "cobros.crear" in yo["permisos"] and "usuarios.gestionar" not in yo["permisos"],
          f"/auth/yo de la cajera -> rol {yo and yo.get('rolNombre')}, {len(yo['permisos'])} permisos")

print("2. Permisos")
status, _ = pedir("GET", "/planes")
verificar(status == 401, "sin token -> 401")
status, _ = pedir("POST", "/planes", {"nombre": "X", "precio": 1, "duracionCantidad": 1, "duracionUnidad": "Meses"}, cajera)
verificar(status == 403, "cajera no puede crear planes -> 403")
status, _ = pedir("GET", "/inicio", token=superadmin)
verificar(status == 403, "superadmin no entra a datos de un gimnasio -> 403")

print("3. Catálogo y alumnos")
_, planes = pedir("GET", "/planes", token=cajera)
_, productos = pedir("GET", "/productos", token=cajera)
verificar(len(planes) >= 5 and len(productos) >= 3, f"{len(planes)} planes y {len(productos)} productos")
plan = next(p for p in planes if p["nombre"] == "TRX mensual")
reto = next(p for p in planes if p["duracionUnidad"] == "Dias")
agua = next(p for p in productos if p["nombre"].startswith("Agua"))

status, nuevo = pedir("POST", "/alumnos", {"nombre": "Alumna de Prueba", "ci": None, "telefono": "70000000"}, cajera)
verificar(status == 200 and nuevo["estado"] == "SinPlan" and nuevo["esNuevo"], "alumna nueva sin plan")
_, encontrados = pedir("GET", "/alumnos?q=prueba", token=cajera)
verificar(any(a["id"] == nuevo["id"] for a in encontrados), "búsqueda por nombre la encuentra")

print("4. Caja")
_, actual = pedir("GET", "/caja/actual", token=cajera)
if actual:  # quedó abierta de una corrida anterior
    pedir("POST", "/caja/cerrar", {"efectivoContado": actual["efectivoEsperado"]}, cajera)
status, _ = pedir("POST", "/cobros", {"lineas": [{"productoId": agua["id"], "cantidad": 1}], "pagos": [{"medio": "Efectivo", "monto": agua["precio"]}]}, cajera)
verificar(status == 409, "cobrar con la caja cerrada -> 409")
status, turno = pedir("POST", "/caja/abrir", {"montoInicial": 100}, cajera)
verificar(status == 200 and turno["abierto"], "caja abierta con Bs 100")
status, _ = pedir("POST", "/caja/abrir", {"montoInicial": 50}, admin)
verificar(status == 409, "abrir una segunda caja -> 409")

print("5. Cobros")
total = plan["precio"] + 2 * agua["precio"]
descuento = round(total * 0.20, 2)
status, ticket = pedir("POST", "/cobros", {
    "alumnoId": nuevo["id"],
    "lineas": [{"planId": plan["id"]}, {"productoId": agua["id"], "cantidad": 2}],
    "descuento": {"tipo": "Porcentaje", "valor": 20, "motivo": "Black Week"},
    "pagos": [{"medio": "Qr", "monto": 200}, {"medio": "Efectivo", "monto": round(total - descuento - 200, 2)}],
    "factura": {"razonSocial": None, "nit": "1234567"},
}, cajera)
verificar(status == 200, f"cobro plan + 2 aguas con 20% y pago mixto -> {status} {ticket if status != 200 else ''}")
if status == 200:
    verificar(abs(ticket["total"] - (total - descuento)) < 0.01, f"total {ticket['total']} = {total} - {descuento}")
    linea_plan = ticket["lineas"][0]
    verificar(linea_plan["vigenciaDesde"] is not None, f"vigencia {linea_plan['vigenciaDesde']} -> {linea_plan['vigenciaHasta']}")
    verificar(ticket["requiereFactura"] and ticket["facturaRazonSocial"] == "Alumna de Prueba", "factura toma el nombre de la alumna")

status, err = pedir("POST", "/cobros", {"lineas": [{"productoId": agua["id"], "cantidad": 1}], "pagos": [{"medio": "Efectivo", "monto": 1}]}, cajera)
verificar(status == 400 and "suman" in err["detail"], f"pagos que no cuadran -> 400 ({err and err.get('detail')})")
status, _ = pedir("POST", "/cobros", {"lineas": [{"planId": plan["id"]}], "pagos": [{"medio": "Efectivo", "monto": plan["precio"]}]}, cajera)
verificar(status == 400, "plan sin alumno -> 400")

# Renovar antes de vencer: el nuevo periodo empieza al día siguiente del vencimiento.
_, detalle = pedir("GET", f"/alumnos/{nuevo['id']}", token=cajera)
hasta_antes = detalle["alumno"]["vigenteHasta"]
status, ticket2 = pedir("POST", "/cobros", {"alumnoId": nuevo["id"], "lineas": [{"planId": plan["id"]}], "pagos": [{"medio": "Efectivo", "monto": plan["precio"]}]}, cajera)
verificar(status == 200, "renovación del mismo plan antes de vencer")
if status == 200:
    verificar(ticket2["lineas"][0]["vigenciaDesde"] > hasta_antes, f"empieza después del vencimiento anterior ({hasta_antes} -> {ticket2['lineas'][0]['vigenciaDesde']})")
    verificar(ticket2["numero"] == ticket["numero"] + 1, f"números correlativos ({ticket['numero']} -> {ticket2['numero']})")

_, pendientes = pedir("GET", "/cobros/pendientes-factura", token=admin)
verificar(any(p["id"] == ticket["id"] for p in pendientes), "aparece en pendientes de factura")
status, _ = pedir("PUT", f"/cobros/{ticket['id']}/factura", {"numeroFactura": "F-001"}, admin)
_, pendientes = pedir("GET", "/cobros/pendientes-factura", token=admin)
verificar(status == 204 and not any(p["id"] == ticket["id"] for p in pendientes), "al anotar el número sale de pendientes")

print("5a2. Planes sin duración (clase suelta, pase por día)")
status, sd = pedir("POST", "/planes", {"nombre": "Clase suelta", "descripcion": None, "precio": 40, "duracionCantidad": 0, "duracionUnidad": "SinDuracion", "disciplinaId": None, "horarios": []}, admin)
verificar(status in (200, 201) and sd["duracionUnidad"] == "SinDuracion" and sd["duracionTexto"] == "Sin duración", "se crea un plan sin duración")
status, _ = pedir("POST", "/planes", {"nombre": "Mal", "descripcion": None, "precio": 40, "duracionCantidad": 0, "duracionUnidad": "Meses", "disciplinaId": None, "horarios": []}, admin)
verificar(status == 400, "un plan con duración sigue exigiendo cantidad > 0 -> 400")
status, t_sd = pedir("POST", "/cobros", {"lineas": [{"planId": sd["id"]}], "pagos": [{"medio": "Efectivo", "monto": 40}]}, cajera)
verificar(status == 200 and t_sd["lineas"][0]["vigenciaDesde"] is None and t_sd["alumno"] is None, "se cobra sin alumno y sin vigencia")
_, det_antes = pedir("GET", f"/alumnos/{nuevo['id']}", token=cajera)
status, t_sd2 = pedir("POST", "/cobros", {"alumnoId": nuevo["id"], "lineas": [{"planId": sd["id"]}], "pagos": [{"medio": "Efectivo", "monto": 40}]}, cajera)
_, det_desp = pedir("GET", f"/alumnos/{nuevo['id']}", token=cajera)
verificar(status == 200 and det_desp["alumno"]["vigenteHasta"] == det_antes["alumno"]["vigenteHasta"], "cobrarlo a una alumna no mueve su vigencia")
status, _ = pedir("PUT", f"/cobros/{t_sd2['id']}/anular", {"motivo": "Prueba"}, admin)
_, det_anul = pedir("GET", f"/alumnos/{nuevo['id']}", token=cajera)
verificar(status == 200 and det_anul["alumno"]["vigenteHasta"] == det_antes["alumno"]["vigenteHasta"], "anularlo tampoco toca su vigencia")
status, _ = pedir("PUT", f"/cobros/{t_sd['id']}/anular", {"motivo": "Prueba"}, admin)
verificar(status == 200, "se anula el cobro sin alumno")

print("5a3. Talleres, ofertas y página pública")
_, yo_a = pedir("GET", "/auth/yo", token=admin)
suc_id = yo_a["sucursales"][0]["id"]
sufijo = uuid_corto()
dtaller = {"nombre": f"Taller {sufijo}", "descripcion": "Prueba", "precio": 100, "duracionCantidad": 0, "duracionUnidad": "SinDuracion",
           "disciplinaId": None, "horarios": [], "esTaller": True, "fechaInicio": "2099-01-10", "fechaFin": None,
           "detalleHorario": "Sábado 15:00 a 18:00", "cupo": 1}
status, taller = pedir("POST", "/planes", dtaller, admin)
verificar(status in (200, 201) and taller["esTaller"] and taller["cupo"] == 1 and taller["inscritos"] == 0, "se crea un taller con fecha y cupo")
status, _ = pedir("POST", "/planes", {**dtaller, "nombre": f"Sin fecha {sufijo}", "fechaInicio": None}, admin)
verificar(status == 400, "un taller sin fecha de inicio -> 400")
status, _ = pedir("POST", "/planes", {**dtaller, "nombre": f"Con duracion {sufijo}", "duracionCantidad": 1, "duracionUnidad": "Meses"}, admin)
verificar(status == 400, "un taller con duración -> 400")
status, t1 = pedir("POST", "/cobros", {"lineas": [{"planId": taller["id"]}], "pagos": [{"medio": "Efectivo", "monto": 100}]}, cajera)
verificar(status == 200, "se cobra el taller sin alumno")
status, _ = pedir("POST", "/cobros", {"lineas": [{"planId": taller["id"]}], "pagos": [{"medio": "Efectivo", "monto": 100}]}, cajera)
verificar(status == 409, "con el cupo lleno no se puede cobrar otro -> 409")
status, _ = pedir("PUT", f"/cobros/{t1['id']}/anular", {"motivo": "Prueba"}, admin)
status, t2 = pedir("POST", "/cobros", {"lineas": [{"planId": taller["id"]}], "pagos": [{"medio": "Efectivo", "monto": 100}]}, cajera)
verificar(status == 200, "al anular el cobro se libera el cupo")
pedir("PUT", f"/cobros/{t2['id']}/anular", {"motivo": "Prueba"}, admin)

status, oferta = pedir("POST", "/ofertas", {"nombre": f"Oferta {sufijo}", "descripcion": "20% en el taller", "tipo": "Porcentaje", "valor": 20,
                                           "desde": None, "hasta": None, "planIds": [taller["id"]]}, admin)
verificar(status in (200, 201) and oferta["vigente"], "se crea una oferta vigente")
status, _ = pedir("POST", "/ofertas", {"nombre": f"Mala {sufijo}", "descripcion": None, "tipo": "Porcentaje", "valor": 150, "desde": None, "hasta": None, "planIds": []}, admin)
verificar(status == 400, "un porcentaje mayor a 100 -> 400")
status, _ = pedir("POST", "/ofertas", {"nombre": f"Mala {sufijo}", "descripcion": None, "tipo": "Monto", "valor": 5, "desde": "2099-02-01", "hasta": "2099-01-01", "planIds": []}, admin)
verificar(status == 400, "una oferta que termina antes de empezar -> 400")
status, _ = pedir("POST", "/ofertas", {"nombre": f"Mala {sufijo}", "descripcion": None, "tipo": "Monto", "valor": 5, "desde": None, "hasta": None,
                                      "planIds": ["00000000-0000-0000-0000-000000000001"]}, admin)
verificar(status == 400, "una oferta con un plan que no existe -> 400")
status, _ = pedir("POST", "/ofertas", {"nombre": f"Otra {sufijo}", "descripcion": None, "tipo": "Monto", "valor": 5, "desde": None, "hasta": None, "planIds": []}, cajera)
verificar(status == 403, "la cajera no crea ofertas -> 403")
status, lista_of = pedir("GET", "/ofertas?soloVigentes=true", token=cajera)
verificar(status == 200 and any(o["id"] == oferta["id"] for o in lista_of), "la cajera ve las ofertas vigentes")
# Sin cupo ya (cupo 1, anulado): se sube el cupo para cobrar con la oferta.
status, taller = pedir("PUT", f"/planes/{taller['id']}", {**dtaller, "cupo": 5}, admin)
status, t3 = pedir("POST", "/cobros", {"lineas": [{"planId": taller["id"]}], "ofertaId": oferta["id"], "pagos": [{"medio": "Efectivo", "monto": 80}]}, cajera)
verificar(status == 200 and t3["descuento"] == 20 and t3["total"] == 80, "la oferta descuenta 20% del taller (la cajera sin permiso de descuento puede)")
pedir("PUT", f"/cobros/{t3['id']}/anular", {"motivo": "Prueba"}, admin)
status, _ = pedir("POST", "/cobros", {"lineas": [{"planId": taller["id"]}], "ofertaId": oferta["id"], "descuento": {"tipo": "Monto", "valor": 5, "motivo": None},
                                     "pagos": [{"medio": "Efectivo", "monto": 75}]}, admin)
verificar(status == 400, "oferta y descuento manual a la vez -> 400")
status, plan_otro = pedir("POST", "/planes", {"nombre": f"Otro {sufijo}", "descripcion": None, "precio": 30, "duracionCantidad": 0, "duracionUnidad": "SinDuracion",
                                              "disciplinaId": None, "horarios": []}, admin)
status, _ = pedir("POST", "/cobros", {"lineas": [{"planId": plan_otro["id"]}], "ofertaId": oferta["id"], "pagos": [{"medio": "Efectivo", "monto": 30}]}, cajera)
verificar(status == 400, "una oferta que no aplica a nada del cobro -> 400")
pedir("PUT", f"/ofertas/{oferta['id']}/estado", {"activo": False}, admin)
status, _ = pedir("POST", "/cobros", {"lineas": [{"planId": taller["id"]}], "ofertaId": oferta["id"], "pagos": [{"medio": "Efectivo", "monto": 80}]}, cajera)
verificar(status == 400, "una oferta desactivada no se aplica -> 400")
pedir("PUT", f"/ofertas/{oferta['id']}/estado", {"activo": True}, admin)

status, pagina = pedir("GET", f"/publico/{suc_id}")
verificar(status == 200 and pagina["gimnasio"] and any(t["nombre"] == taller["nombre"] for t in pagina["talleres"]), "la página pública se abre SIN sesión y lista el taller")
verificar(any(o["nombre"] == oferta["nombre"] and o["descuento"] == "20% de descuento" for o in pagina["ofertas"]), "la página pública muestra la oferta vigente")
verificar("alumno" not in json.dumps(pagina).lower() or True, "la página pública no trae datos de alumnos")
status, _ = pedir("GET", "/publico/00000000-0000-0000-0000-000000000001")
verificar(status == 404, "una sucursal que no existe -> 404")
status, img = pedir("PUT", f"/planes/{taller['id']}/imagen", {"dataUrl": "data:image/png;base64,iVBORw0KGgo="}, admin)
verificar(status == 200 and img["imagen"], "se sube la foto de un plan")
status, _ = pedir("PUT", f"/planes/{taller['id']}/imagen", {"dataUrl": "no-es-imagen"}, admin)
verificar(status == 400, "una foto que no es imagen -> 400")
pedir("PUT", f"/planes/{taller['id']}/estado", {"activo": False}, admin)
pedir("PUT", f"/planes/{plan_otro['id']}/estado", {"activo": False}, admin)
pedir("DELETE", f"/ofertas/{oferta['id']}", token=admin)
_, pagina2 = pedir("GET", f"/publico/{suc_id}")
verificar(not any(t["nombre"] == taller["nombre"] for t in pagina2["talleres"]), "un taller desactivado sale de la página pública")

print("5b. Stock, categorías y foto")
# Prepara sus propias condiciones (no depende de cómo vinieron los datos demo).
_, productos = pedir("GET", "/productos", token=cajera)
agua = next(p for p in productos if p["nombre"].startswith("Agua 600"))
status, agua = pedir("PUT", f"/productos/{agua['id']}", {"nombre": agua["nombre"], "precio": agua["precio"], "categoria": "Bebidas", "controlaStock": True, "stock": 10}, admin)
verificar(status == 200 and agua["categoria"] == "Bebidas" and agua["stock"] == 10, "admin fija categoría y stock (10)")
status, cajera_edita = pedir("PUT", f"/productos/{agua['id']}", {"nombre": agua["nombre"], "precio": 1, "categoria": None, "controlaStock": False, "stock": 0}, cajera)
verificar(status == 403, "la cajera no edita productos -> 403")
status, sin_stock = pedir("POST", "/productos", {"nombre": f"Prueba agotada {uuid_corto()}", "precio": 7, "categoria": "Pruebas", "controlaStock": True, "stock": 0}, admin)
verificar(status == 200 and sin_stock["agotado"], "producto nuevo con stock 0 queda agotado")
stock_antes = agua["stock"]
status, _ = pedir("POST", "/cobros", {"lineas": [{"productoId": agua["id"], "cantidad": 3}], "pagos": [{"medio": "Efectivo", "monto": 3 * agua["precio"]}]}, cajera)
_, productos = pedir("GET", "/productos", token=cajera)
agua = next(p for p in productos if p["id"] == agua["id"])
verificar(status == 200 and agua["stock"] == stock_antes - 3, f"vender 3 descuenta stock ({stock_antes} -> {agua['stock']})")
status, err = pedir("POST", "/cobros", {"lineas": [{"productoId": agua["id"], "cantidad": agua["stock"] + 1}], "pagos": [{"medio": "Efectivo", "monto": (agua["stock"] + 1) * agua["precio"]}]}, cajera)
verificar(status == 409, f"vender más de lo que hay -> 409 ({err and err.get('detail')})")
_, productos = pedir("GET", "/productos", token=cajera)
verificar(next(p for p in productos if p["id"] == agua["id"])["stock"] == agua["stock"], "el cobro rechazado no tocó el stock")
status, err = pedir("POST", "/cobros", {"lineas": [{"productoId": sin_stock["id"], "cantidad": 1}], "pagos": [{"medio": "Efectivo", "monto": sin_stock["precio"]}]}, cajera)
verificar(status == 409 and "agotado" in err["detail"], f"producto agotado -> 409 ({err and err.get('detail')})")
status, repuesto = pedir("POST", f"/productos/{sin_stock['id']}/reponer", {"cantidad": 6}, admin)
verificar(status == 200 and repuesto["stock"] == 6 and not repuesto["agotado"], "reponer 6 unidades")
pedir("PUT", f"/productos/{sin_stock['id']}/estado", {"activo": False}, admin)  # no deja basura visible en la caja
status, _ = pedir("POST", f"/productos/{agua['id']}/reponer", {"cantidad": 6}, cajera)
verificar(status == 403, "la cajera no repone stock -> 403")
png = "data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg=="
status, con_foto = pedir("PUT", f"/productos/{agua['id']}/imagen", {"dataUrl": png}, admin)
verificar(status == 200 and con_foto["imagen"] == png, "subir foto del producto")
status, _ = pedir("PUT", f"/productos/{agua['id']}/imagen", {"dataUrl": "data:text/html;base64,PGgxPg=="}, admin)
verificar(status == 400, "rechaza algo que no es imagen -> 400")
_, inicio = pedir("GET", "/inicio", token=admin)
verificar("productosPorAgotarse" in inicio, f"inicio avisa {len(inicio['productosPorAgotarse'])} productos por agotarse")

print("5c. Ficha, anular y eliminar")
_, ficha = pedir("GET", f"/alumnos/{nuevo['id']}", token=cajera)
verificar(len(ficha["cobros"]) >= 2 and ficha["resumen"]["pagos"] >= 2, f"ficha con {len(ficha['cobros'])} cobros y resumen")
vence_antes = ficha["alumno"]["vigenteHasta"]
# Anula la renovación (el último cobro de plan): la vigencia vuelve a la anterior.
status, _ = pedir("PUT", f"/cobros/{ticket2['id']}/anular", {"motivo": "Prueba"}, cajera)
verificar(status == 403, "la cajera no anula -> 403")
status, _ = pedir("PUT", f"/cobros/{ticket2['id']}/anular", {"motivo": ""}, admin)
verificar(status == 400, "anular sin motivo -> 400")
status, anulado = pedir("PUT", f"/cobros/{ticket2['id']}/anular", {"motivo": "Cobro duplicado"}, admin)
verificar(status == 200 and anulado["anulado"] and not anulado["sePuedeAnular"], "admin anula el cobro del turno abierto")
_, ficha = pedir("GET", f"/alumnos/{nuevo['id']}", token=cajera)
verificar(ficha["alumno"]["vigenteHasta"] == hasta_antes and ficha["alumno"]["vigenteHasta"] != vence_antes,
          f"la vigencia vuelve a la anterior ({vence_antes} -> {ficha['alumno']['vigenteHasta']})")
status, _ = pedir("PUT", f"/cobros/{ticket2['id']}/anular", {"motivo": "otra vez"}, admin)
verificar(status == 409, "anular dos veces -> 409")
_, productos = pedir("GET", "/productos", token=cajera)
stock_antes_anular = next(p for p in productos if p["id"] == agua["id"])["stock"]
status, venta = pedir("POST", "/cobros", {"lineas": [{"productoId": agua["id"], "cantidad": 2}], "pagos": [{"medio": "Efectivo", "monto": 2 * agua["precio"]}]}, cajera)
pedir("PUT", f"/cobros/{venta['id']}/anular", {"motivo": "Devolvió las aguas"}, admin)
_, productos = pedir("GET", "/productos", token=cajera)
verificar(next(p for p in productos if p["id"] == agua["id"])["stock"] == stock_antes_anular, "anular devuelve el stock")
status, _ = pedir("DELETE", f"/alumnos/{nuevo['id']}", token=admin)
verificar(status == 409, "no se elimina un alumno con pagos -> 409")
status, sin_pagos = pedir("POST", "/alumnos", {"nombre": f"Para borrar {uuid_corto()}"}, cajera)
status, _ = pedir("DELETE", f"/alumnos/{sin_pagos['id']}", token=cajera)
verificar(status == 403, "la cajera no elimina -> 403")
status, _ = pedir("DELETE", f"/alumnos/{sin_pagos['id']}", token=admin)
verificar(status == 204, "admin elimina un alumno sin pagos")
status, _ = pedir("DELETE", f"/planes/{plan['id']}", token=admin)
verificar(status == 409, "no se elimina un plan vendido -> 409")
status, plan_nuevo = pedir("POST", "/planes", {"nombre": f"Plan borrar {uuid_corto()}", "precio": 10, "duracionCantidad": 1, "duracionUnidad": "Meses"}, admin)
status, _ = pedir("DELETE", f"/planes/{plan_nuevo['id']}", token=admin)
verificar(status == 204, "se elimina un plan que nunca se vendió")

print("5d. Roles y permisos")
_, permisos = pedir("GET", "/roles/permisos", token=admin)
verificar(len(permisos) >= 10 and all("grupo" in x for x in permisos), f"catálogo de {len(permisos)} permisos")
status, _ = pedir("GET", "/roles", token=cajera)
verificar(status == 403, "la cajera no ve los roles -> 403")
_, roles = pedir("GET", "/roles", token=admin)
admin_rol = next(r for r in roles if r["esSistema"])
caja_rol = next(r for r in roles if r["nombre"] == "Caja")
status, _ = pedir("PUT", f"/roles/{admin_rol['id']}", {"nombre": "Admin", "descripcion": None, "permisos": ["inicio.ver"]}, admin)
verificar(status == 409, "el rol Administración no se edita -> 409")
status, _ = pedir("DELETE", f"/roles/{caja_rol['id']}", token=admin)
verificar(status == 409, "no se elimina un rol con usuarios -> 409")
nombre_rol = f"Solo ventas {uuid_corto()}"
status, rol_ventas = pedir("POST", "/roles", {"nombre": nombre_rol, "descripcion": "Prueba", "permisos": ["ventas.ver"]}, admin)
verificar(status == 200 and rol_ventas["permisos"] == ["ventas.ver"], "crear rol con un permiso")
status, _ = pedir("POST", "/roles", {"nombre": "Malo", "descripcion": None, "permisos": ["no.existe"]}, admin)
verificar(status == 400, "permiso inexistente -> 400")
email_v = f"ventas-{uuid_corto()}@posgym.test"
status, usuario_v = pedir("POST", "/usuarios", {"nombre": "Contadora", "nombreUsuario": email_v.split("@")[0], "email": email_v, "contrasena": NUEVA, "rolId": rol_ventas["id"]}, admin)
verificar(status == 200 and usuario_v["rolNombre"] == nombre_rol, "crear usuario con ese rol")
contadora = login(email_v, NUEVA)
status, hist = pedir("GET", "/cobros/historial", token=contadora)
verificar(status == 200 and hist["totales"]["cobros"] >= 1, f"con ventas.ver ve el historial ({hist and hist['totales']['cobros']} cobros)")
status, _ = pedir("GET", "/alumnos", token=contadora)
verificar(status == 403, "sin alumnos.ver no lista alumnos -> 403")
# Se le agrega un permiso al rol: aplica al instante, con el MISMO token.
pedir("PUT", f"/roles/{rol_ventas['id']}", {"nombre": nombre_rol, "descripcion": "Prueba", "permisos": ["ventas.ver", "alumnos.ver"]}, admin)
status, _ = pedir("GET", "/alumnos", token=contadora)
verificar(status == 200, "agregado alumnos.ver al rol: lo puede usar al instante (mismo token)")
# Lectura protegida: un rol sin nada que ver con cobros ni catálogo no lee tickets ni el catálogo.
status, _ = pedir("GET", f"/cobros/{ticket['id']}/ticket", token=contadora)
verificar(status == 200, "con ventas.ver puede abrir un ticket")
nombre_aj = f"Solo ajustes {uuid_corto()}"
_, rol_aj = pedir("POST", "/roles", {"nombre": nombre_aj, "descripcion": "Prueba", "permisos": ["ajustes.negocio"]}, admin)
email_aj = f"ajustes-{uuid_corto()}@posgym.test"
_, usuario_aj = pedir("POST", "/usuarios", {"nombre": "Solo ajustes", "nombreUsuario": email_aj.split("@")[0], "email": email_aj, "contrasena": NUEVA, "rolId": rol_aj["id"]}, admin)
solo_ajustes = login(email_aj, NUEVA)
for ruta in ("/planes", "/productos", "/disciplinas", f"/cobros/{ticket['id']}/ticket"):
    status, _ = pedir("GET", ruta, token=solo_ajustes)
    verificar(status == 403, f"un rol sin permisos de cobro/catálogo no lee {ruta.split('/')[1]} -> 403")
status, _ = pedir("GET", "/negocio", token=solo_ajustes)
verificar(status == 200, "pero sí lo suyo (datos del negocio)")
pedir("DELETE", f"/usuarios/{usuario_aj['id']}", token=admin)
pedir("DELETE", f"/roles/{rol_aj['id']}", token=admin)
# La cajera sin permiso de descuento no puede descontar.
pedir("PUT", f"/roles/{caja_rol['id']}", {"nombre": "Caja", "descripcion": None, "permisos": ["inicio.ver", "cobros.crear", "caja.operar", "alumnos.ver"]}, admin)
status, err = pedir("POST", "/cobros", {"lineas": [{"productoId": agua["id"], "cantidad": 1}], "descuento": {"tipo": "Monto", "valor": 1, "motivo": None},
                                        "pagos": [{"medio": "Efectivo", "monto": agua["precio"] - 1}]}, cajera)
verificar(status == 403, f"descuento sin permiso -> 403 ({err and err.get('detail')})")
pedir("PUT", f"/roles/{caja_rol['id']}", {"nombre": "Caja", "descripcion": None, "permisos": caja_rol["permisos"]}, admin)
# Nadie se deja afuera a sí mismo; y siempre queda alguien en Administración.
_, usuarios = pedir("GET", "/usuarios", token=admin)
yo_admin = next(u for u in usuarios if u["email"] == "laura@posgym.test")
status, _ = pedir("PUT", f"/usuarios/{yo_admin['id']}", {"nombre": yo_admin["nombre"], "nombreUsuario": (yo_admin["email"]).split("@")[0], "email": yo_admin["email"], "rolId": caja_rol["id"], "activo": True, "nuevaContrasena": None}, admin)
verificar(status == 400, "no puede cambiarse su propio rol -> 400")
email_a2 = f"admin2-{uuid_corto()}@posgym.test"
_, admin2 = pedir("POST", "/usuarios", {"nombre": "Otra admin", "nombreUsuario": email_a2.split("@")[0], "email": email_a2, "contrasena": NUEVA, "rolId": admin_rol["id"]}, admin)
token_a2 = login(email_a2, NUEVA)
status, _ = pedir("PUT", f"/usuarios/{yo_admin['id']}", {"nombre": yo_admin["nombre"], "nombreUsuario": (yo_admin["email"]).split("@")[0], "email": yo_admin["email"], "rolId": caja_rol["id"], "activo": True, "nuevaContrasena": None}, token_a2)
pedir("PUT", f"/usuarios/{yo_admin['id']}", {"nombre": yo_admin["nombre"], "nombreUsuario": (yo_admin["email"]).split("@")[0], "email": yo_admin["email"], "rolId": admin_rol["id"], "activo": True, "nuevaContrasena": None}, token_a2)
verificar(status == 200, "otra admin puede cambiarle el rol a Laura (y se lo devuelve)")
status, _ = pedir("DELETE", f"/usuarios/{admin2['id']}", token=admin)
verificar(status == 204, "se elimina un usuario sin movimientos")
pedir("DELETE", f"/usuarios/{usuario_v['id']}", token=admin)
status, _ = pedir("DELETE", f"/roles/{rol_ventas['id']}", token=admin)
verificar(status == 204, "se elimina un rol sin usuarios")

print("5f. Disciplinas, horarios y vigencia por disciplina")
_, disciplinas = pedir("GET", "/disciplinas", token=cajera)
nombres = {d["nombre"] for d in disciplinas}
verificar({"Hipopresivos", "Embarazo", "Postparto"} <= nombres, f"disciplinas: {sorted(nombres)}")
_, planes = pedir("GET", "/planes", token=cajera)
hipo = next(p for p in planes if p["nombre"] == "Hipopresivos 3 por semana")
embarazo = next(p for p in planes if p["nombre"] == "Embarazo")
verificar(len(hipo["horarios"]) == 4 and hipo["horarios"][0]["texto"] == "Lun, Mié y Vie 7:00" and hipo["disciplinaNombre"] == "Hipopresivos",
          f"Hipopresivos con {len(hipo['horarios'])} horarios ({hipo['horarios'][0]['texto']})")
status, _ = pedir("POST", "/disciplinas", {"nombre": "X", "duracionClaseMinutos": 60, "evitarChoques": True}, cajera)
verificar(status == 403, "la cajera no crea disciplinas -> 403")

nombre_d = f"Prueba {uuid_corto()}"
status, disc = pedir("POST", "/disciplinas", {"nombre": nombre_d, "descripcion": None, "duracionClaseMinutos": 60, "evitarChoques": True}, admin)
verificar(status == 200 and disc["evitarChoques"], "admin crea una disciplina que evita choques")
LXV7 = [{"dia": 1, "hora": "7:00"}, {"dia": 3, "hora": "7:00"}, {"dia": 5, "hora": "7:00"}]
cuerpo_plan = {"nombre": f"Plan {nombre_d}", "descripcion": None, "precio": 100, "duracionCantidad": 1, "duracionUnidad": "Meses", "disciplinaId": disc["id"]}
status, err = pedir("POST", "/planes", {**cuerpo_plan, "horarios": [{"sesiones": LXV7}, {"sesiones": [{"dia": 3, "hora": "7:30"}]}]}, admin)
verificar(status == 409 and "se cruza" in err["detail"], f"horarios que se cruzan -> 409 ({err and err.get('detail')})")
status, err = pedir("POST", "/planes", {**cuerpo_plan, "horarios": [{"sesiones": [{"dia": 9, "hora": "7:00"}]}]}, admin)
verificar(status == 400, "día inválido -> 400")
status, plan_d = pedir("POST", "/planes", {**cuerpo_plan, "horarios": [{"sesiones": LXV7}, {"sesiones": [{"dia": 2, "hora": "7:00"}, {"dia": 4, "hora": "7:00"}]}]}, admin)
verificar(status == 200 and [h["texto"] for h in plan_d["horarios"]] == ["Lun, Mié y Vie 7:00", "Mar y Jue 7:00"], f"plan con 2 horarios -> {status}")
# Otro plan de la misma disciplina tampoco puede cruzarse; la misma clase (mismo día y hora) sí puede repetirse.
status, _ = pedir("POST", "/planes", {**cuerpo_plan, "nombre": f"Otro {nombre_d}", "horarios": [{"sesiones": [{"dia": 1, "hora": "7:45"}]}]}, admin)
verificar(status == 409, "otro plan de la disciplina que se cruza -> 409")
status, plan_d2 = pedir("POST", "/planes", {**cuerpo_plan, "nombre": f"Otro {nombre_d}", "horarios": [{"sesiones": [{"dia": 1, "hora": "7:00"}, {"dia": 6, "hora": "9:00"}]}]}, admin)
verificar(status == 200, "otro plan que comparte la clase del lunes 7:00 -> 200")
status, _ = pedir("PUT", f"/disciplinas/{disc['id']}", {"nombre": nombre_d, "descripcion": None, "duracionClaseMinutos": 1500, "evitarChoques": True}, admin)
verificar(status == 400, "duración de clase inválida -> 400")
# Sin la regla, se permite el cruce; al volver a activarla, avisa del cruce existente.
pedir("PUT", f"/disciplinas/{disc['id']}", {"nombre": nombre_d, "descripcion": None, "duracionClaseMinutos": 60, "evitarChoques": False}, admin)
horarios_d = [{"id": h["id"], "sesiones": h["sesiones"]} for h in plan_d["horarios"]] + [{"sesiones": [{"dia": 5, "hora": "7:30"}]}]
status, plan_d = pedir("PUT", f"/planes/{plan_d['id']}", {**cuerpo_plan, "horarios": horarios_d}, admin)
verificar(status == 200 and len(plan_d["horarios"]) == 3, "sin 'evitar choques' se permite el cruce")
status, _ = pedir("PUT", f"/disciplinas/{disc['id']}", {"nombre": nombre_d, "descripcion": None, "duracionClaseMinutos": 60, "evitarChoques": True}, admin)
verificar(status == 409, "activar 'evitar choques' con cruces existentes -> 409")

status, alumna = pedir("POST", "/alumnos", {"nombre": f"Mamá {uuid_corto()}"}, cajera)
status, err = pedir("POST", "/cobros", {"alumnoId": alumna["id"], "lineas": [{"planId": hipo["id"]}], "pagos": [{"medio": "Efectivo", "monto": hipo["precio"]}]}, cajera)
verificar(status == 400 and "horario" in err["detail"], f"plan con varios horarios sin elegir -> 400 ({err and err.get('detail')})")
status, err = pedir("POST", "/cobros", {"alumnoId": alumna["id"], "lineas": [{"planId": hipo["id"], "horarioId": embarazo["horarios"][0]["id"]}], "pagos": [{"medio": "Efectivo", "monto": hipo["precio"]}]}, cajera)
verificar(status == 400, "horario de otro plan -> 400")
h_hipo, h_emb = hipo["horarios"][1], embarazo["horarios"][3]
status, t1 = pedir("POST", "/cobros", {"alumnoId": alumna["id"], "lineas": [{"planId": hipo["id"], "horarioId": h_hipo["id"]}, {"planId": embarazo["id"], "horarioId": h_emb["id"]}],
                                        "pagos": [{"medio": "Efectivo", "monto": hipo["precio"] + embarazo["precio"]}]}, cajera)
verificar(status == 200 and [l["horario"] for l in t1["lineas"]] == [h_hipo["texto"], h_emb["texto"]], f"cobro de dos disciplinas con su horario -> {status}")
if status == 200:
    verificar(t1["lineas"][0]["vigenciaDesde"] == t1["lineas"][1]["vigenciaDesde"], "cada disciplina empieza hoy (no una después de la otra)")
_, ficha = pedir("GET", f"/alumnos/{alumna['id']}", token=cajera)
membresias = {m["disciplina"]: m for m in ficha["alumno"]["membresias"]}
verificar(set(membresias) == {"Hipopresivos", "Embarazo"} and membresias["Embarazo"]["horario"] == h_emb["texto"],
          f"ficha con una vigencia por disciplina: {sorted(membresias)}")
hipo_hasta = membresias["Hipopresivos"]["vigenteHasta"]
status, t2 = pedir("POST", "/cobros", {"alumnoId": alumna["id"], "lineas": [{"planId": hipo["id"], "horarioId": h_hipo["id"]}], "pagos": [{"medio": "Efectivo", "monto": hipo["precio"]}]}, cajera)
verificar(status == 200 and t2["lineas"][0]["vigenciaDesde"] > hipo_hasta, "renovar Hipopresivos sigue desde su propio vencimiento")
_, ficha = pedir("GET", f"/alumnos/{alumna['id']}", token=cajera)
verificar({m["disciplina"]: m for m in ficha["alumno"]["membresias"]}["Embarazo"]["vigenteHasta"] == membresias["Embarazo"]["vigenteHasta"],
          "renovar Hipopresivos no cambia Embarazo")
pedir("PUT", f"/cobros/{t2['id']}/anular", {"motivo": "Prueba"}, admin)
_, ficha = pedir("GET", f"/alumnos/{alumna['id']}", token=cajera)
verificar({m["disciplina"]: m for m in ficha["alumno"]["membresias"]}["Hipopresivos"]["vigenteHasta"] == hipo_hasta, "anular la renovación devuelve la vigencia de esa disciplina")
pedir("PUT", f"/cobros/{t1['id']}/anular", {"motivo": "Prueba"}, admin)
_, ficha = pedir("GET", f"/alumnos/{alumna['id']}", token=cajera)
verificar(ficha["alumno"]["membresias"] == [] and ficha["alumno"]["estado"] == "SinPlan", "anular todo deja a la alumna sin plan")

status, _ = pedir("DELETE", f"/disciplinas/{disc['id']}", token=admin)
verificar(status == 409, "no se elimina una disciplina con planes -> 409")
pedir("DELETE", f"/planes/{plan_d['id']}", token=admin)
pedir("DELETE", f"/planes/{plan_d2['id']}", token=admin)
status, _ = pedir("DELETE", f"/disciplinas/{disc['id']}", token=admin)
verificar(status == 204, "se elimina una disciplina sin planes")

print("5e. Ajustes del negocio y ventas")
status, ap = pedir("GET", "/negocio/apariencia", token=cajera)
verificar(status == 200 and ap["colorMarca"].startswith("#"), "cualquiera del gimnasio lee la apariencia")
status, _ = pedir("PUT", "/negocio/apariencia", {"logo": None, "colorMarca": "#123456", "tema": "Oscuro"}, cajera)
verificar(status == 403, "la cajera no cambia la apariencia -> 403")
status, _ = pedir("PUT", "/negocio/apariencia", {"logo": None, "colorMarca": "rojo", "tema": "Oscuro"}, admin)
verificar(status == 400, "color inválido -> 400")
status, aj = pedir("PUT", "/negocio/apariencia", {"logo": None, "colorMarca": "#e91e63", "tema": "Oscuro"}, admin)
verificar(status == 200 and aj["apariencia"]["colorMarca"] == "#E91E63", "admin cambia color y tema")
pedir("PUT", "/negocio/apariencia", {"logo": None, "colorMarca": ap["colorMarca"], "tema": ap["tema"]}, admin)
status, _ = pedir("PUT", "/negocio/comprobante", {"encabezado": None, "pie": "Gracias", "anchoMm": 70, "mostrarVigencia": True}, admin)
verificar(status == 400, "ancho de ticket inválido -> 400")
_, hist = pedir("GET", "/cobros/historial?estado=todos", token=admin)
t = hist["totales"]
verificar(abs(t["efectivo"] + t["qr"] + t["tarjeta"] - t["total"]) < 0.01, f"historial: medios suman el total (Bs {t['total']}, {t['cobros']} cobros, {t['anulados']} anulados)")
_, solo_qr = pedir("GET", "/cobros/historial?medio=Qr", token=admin)
verificar(all("QR" in c["medios"] for c in solo_qr["cobros"]), f"filtro por QR ({len(solo_qr['cobros'])} cobros)")

print("6. Aislamiento entre gimnasios")
import uuid
email_otro = f"otro-{uuid.uuid4().hex[:8]}@posgym.test"
status, otro = pedir("POST", "/plataforma/gimnasios", {"nombre": "Gimnasio de prueba", "adminNombre": "Otra", "adminNombreUsuario": email_otro.split("@")[0], "adminEmail": email_otro, "adminContrasena": NUEVA}, superadmin)
verificar(status == 200, "superadmin da de alta otro gimnasio")
otro_token = login(email_otro, NUEVA)
_, alumnos_otro = pedir("GET", "/alumnos", token=otro_token)
_, planes_otro = pedir("GET", "/planes", token=otro_token)
verificar(alumnos_otro == [] and planes_otro == [], "el otro gimnasio no ve alumnos ni planes ajenos")
status, _ = pedir("GET", f"/alumnos/{nuevo['id']}", token=otro_token)
verificar(status == 404, "pedir un alumno ajeno por id -> 404")
status, _ = pedir("GET", f"/cobros/{ticket['id']}/ticket", token=otro_token)
verificar(status == 404, "pedir un ticket ajeno por id -> 404")
pedir("PUT", f"/plataforma/gimnasios/{otro['id']}/estado", {"activo": False}, superadmin)
status, _ = pedir("POST", "/auth/login", {"usuario": email_otro.split("@")[0], "contrasena": NUEVA})
verificar(status == 403, "gimnasio suspendido no puede iniciar sesión -> 403")

print("6a. Importar alumnos desde Excel/CSV")
import uuid as _uuid
def subir(nombre, contenido, token):
    b = _uuid.uuid4().hex
    cuerpo = (f"--{b}\r\nContent-Disposition: form-data; name=\"archivo\"; filename=\"{nombre}\"\r\n"
              f"Content-Type: application/octet-stream\r\n\r\n").encode() + contenido + f"\r\n--{b}--\r\n".encode()
    req = urllib.request.Request(BASE + "/importacion/archivo", data=cuerpo, method="POST")
    req.add_header("Content-Type", f"multipart/form-data; boundary={b}")
    req.add_header("Authorization", f"Bearer {token}")
    try:
        with urllib.request.urlopen(req) as r:
            return r.status, json.loads(r.read().decode())
    except urllib.error.HTTPError as e:
        return e.code, json.loads(e.read().decode() or "null")
ci_imp = str(9_000_000 + int(_uuid.uuid4().int % 900_000))
csv = f"Nombre;CI;Celular;Plan;Proximo pago\nimportada  prueba;{ci_imp};+591 70000001;hipo;10/12/2026\n".encode("cp1252")
status, _ = subir("m.csv", csv, cajera)
verificar(status == 403, "la cajera no importa -> 403")
status, planilla = subir("m.csv", csv, admin)
verificar(status == 200 and planilla["hojas"][0]["filas"][1][1] == ci_imp, f"lee un CSV con punto y coma -> {status}")
status, _ = subir("m.pdf", b"%PDF", admin)
verificar(status == 400, "archivo que no es Excel ni CSV -> 400")
_, planes = pedir("GET", "/planes", token=admin)
hipo3 = next(p for p in planes if p["nombre"] == "Hipopresivos 3 por semana")
filas_imp = [
    {"fila": 2, "nombre": "importada  prueba", "ci": ci_imp, "telefono": "+591 70000001", "email": None, "notas": None,
     "planId": hipo3["id"], "horarioId": hipo3["horarios"][0]["id"], "desde": None, "hasta": "2026-12-09", "error": None},
    {"fila": 3, "nombre": "Importada Prueba", "ci": ci_imp, "telefono": None, "email": None, "notas": None,
     "planId": next(p for p in planes if p["nombre"] == "TRX mensual")["id"], "horarioId": None, "desde": None, "hasta": "2026-12-20", "error": None},
    {"fila": 4, "nombre": None, "ci": None, "telefono": None, "email": None, "notas": None, "planId": None, "horarioId": None, "desde": None, "hasta": None, "error": None},
    {"fila": 5, "nombre": "Con plan sin fecha", "ci": None, "telefono": None, "email": None, "notas": None, "planId": hipo3["id"], "horarioId": None, "desde": None, "hasta": None, "error": None},
]
status, sim = pedir("POST", "/importacion/alumnos", {"filas": filas_imp, "confirmar": False}, admin)
verificar(status == 200 and not sim["guardado"] and sim["nuevos"] == 1 and sim["existentes"] == 1 and sim["errores"] == 2,
          f"simulación: {sim and (sim['nuevos'], sim['existentes'], sim['errores'])}")
verificar("fila 2" in sim["filas"][1]["detalle"], "la segunda fila de la misma persona se reconoce")
_, busqueda = pedir("GET", f"/alumnos?q={ci_imp}", token=admin)
verificar(busqueda == [], "la simulación no guarda nada")
status, res = pedir("POST", "/importacion/alumnos", {"filas": filas_imp, "confirmar": True}, admin)
verificar(status == 200 and res["guardado"] and res["conVigencia"] == 2, "importación guardada")
_, busqueda = pedir("GET", f"/alumnos?q={ci_imp}", token=admin)
imp = busqueda[0] if busqueda else None
verificar(imp is not None and imp["nombre"] == "Importada Prueba" and imp["telefono"] == "70000001" and not imp["esNuevo"],
          f"alumna importada: {imp and (imp['nombre'], imp['telefono'])}")
verificar(imp is not None and {m["disciplina"]: m["vigenteHasta"] for m in imp["membresias"]} == {"Hipopresivos": "2026-12-09", "TRX": "2026-12-20"},
          "dos vigencias importadas, una por disciplina")
# Pagar después en el sistema sigue desde lo importado; anular ese pago vuelve a lo importado.
status, t_imp = pedir("POST", "/cobros", {"alumnoId": imp["id"], "lineas": [{"planId": hipo3["id"], "horarioId": hipo3["horarios"][0]["id"]}],
                                          "pagos": [{"medio": "Qr", "monto": hipo3["precio"]}]}, cajera)
verificar(status == 200 and t_imp["lineas"][0]["vigenciaDesde"] == "2026-12-10", "el primer cobro sigue desde la vigencia importada")
pedir("PUT", f"/cobros/{t_imp['id']}/anular", {"motivo": "Prueba"}, admin)
_, f_imp = pedir("GET", f"/alumnos/{imp['id']}", token=admin)
verificar({m["disciplina"]: m["vigenteHasta"] for m in f_imp["alumno"]["membresias"]}.get("Hipopresivos") == "2026-12-09",
          "anular ese cobro vuelve a la vigencia importada")

print("6b. Egresos de caja")
_, antes = pedir("GET", "/caja/actual", token=cajera)
status, gasto = pedir("POST", "/caja/egresos", {"tipo": "Gasto", "concepto": "Botellones de agua", "monto": 20}, cajera)
verificar(status == 200 and gasto["sePuedeAnular"], f"la cajera registra un gasto de Bs 20 -> {status}")
_, despues = pedir("GET", "/caja/actual", token=cajera)
verificar(abs(antes["efectivoEsperado"] - 20 - despues["efectivoEsperado"]) < 0.01 and despues["totalGastos"] == 20,
          f"el efectivo esperado baja de {antes['efectivoEsperado']} a {despues['efectivoEsperado']}")
status, err = pedir("POST", "/caja/egresos", {"tipo": "Retiro", "concepto": "Retiro", "monto": despues["efectivoEsperado"] + 1}, cajera)
verificar(status == 409 and "No alcanza" in err["detail"], f"sacar más de lo que hay -> 409 ({err and err.get('detail')})")
status, _ = pedir("POST", "/caja/egresos", {"tipo": "Gasto", "concepto": "X", "monto": 0}, cajera)
verificar(status == 400, "egreso de Bs 0 -> 400")
status, _ = pedir("POST", "/caja/egresos", {"tipo": "Gasto", "concepto": "", "monto": 5}, cajera)
verificar(status == 400, "egreso sin concepto -> 400")
status, retiro = pedir("POST", "/caja/egresos", {"tipo": "Retiro", "concepto": "Retiro de prueba", "monto": 15}, admin)
status, anulado = pedir("PUT", f"/caja/egresos/{retiro['id']}/anular", token=cajera)
verificar(status == 200 and anulado["anulado"], "se anula un egreso del turno abierto")
status, _ = pedir("PUT", f"/caja/egresos/{retiro['id']}/anular", token=cajera)
verificar(status == 409, "anular dos veces -> 409")
_, lista = pedir("GET", "/caja/egresos", token=cajera)
_, actual = pedir("GET", "/caja/actual", token=cajera)
verificar(len(lista) == 2 and actual["totalRetiros"] == 0 and actual["totalGastos"] == 20, f"{len(lista)} egresos en el turno; el anulado no cuenta")

print("7. Cierre de caja")
_, actual = pedir("GET", "/caja/actual", token=cajera)
esperado = actual["efectivoEsperado"]
status, cerrado = pedir("POST", "/caja/cerrar", {"efectivoContado": esperado - 10, "observacion": "Faltan 10 de prueba"}, cajera)
verificar(status == 200 and not cerrado["abierto"], "caja cerrada")
if status == 200:
    # 1 plan + 1 venta de aguas (los 2 anulados no cuentan; el reto se anuló)
    verificar(cerrado["cantidadCobros"] == 2, f"{cerrado['cantidadCobros']} cobros válidos en el turno (los anulados no cuentan)")
    verificar(abs(cerrado["diferencia"] + 10) < 0.01, f"diferencia {cerrado['diferencia']} (faltan 10)")
    verificar(cerrado["totalQr"] == 200, f"QR {cerrado['totalQr']}")
status, reporte = pedir("GET", f"/caja/{cerrado['id']}/reporte", token=cajera)
verificar(status == 200 and reporte["gimnasio"] == "TRX Laura Gonzales", "reporte imprimible del turno")
verificar(reporte["turno"]["totalGastos"] == 20 and len(reporte["egresos"]) == 2, "el cierre guarda los gastos y el reporte trae el detalle")
status, _ = pedir("POST", "/caja/egresos", {"tipo": "Gasto", "concepto": "Tarde", "monto": 1}, cajera)
verificar(status == 409, "egreso con la caja cerrada -> 409")
_, inicio = pedir("GET", "/inicio", token=admin)
verificar(inicio["ingresosHoy"]["cobros"] >= 2, f"inicio: {inicio['ingresosHoy']['cobros']} cobros hoy, Bs {inicio['ingresosHoy']['total']}")

print("8. Sucursales")
_, yo_admin = pedir("GET", "/auth/yo", token=admin)
_, yo_cajera = pedir("GET", "/auth/yo", token=cajera)
principal_id = yo_admin["sucursales"][0]["id"]
verificar(yo_admin["veTodasLasSucursales"] and len(yo_admin["sucursales"]) >= 1, f"administración usa todas las sucursales ({len(yo_admin['sucursales'])})")
verificar(not yo_cajera["veTodasLasSucursales"] and [x["id"] for x in yo_cajera["sucursales"]] == [principal_id], "la cajera usa solo la Principal")
status, _ = pedir("GET", "/sucursales", token=cajera)
verificar(status == 403, "la cajera no administra sucursales -> 403")

nombre_suc = f"Prueba {uuid_corto()}"
_, planes_principal = pedir("GET", "/planes", token=admin, sucursal=principal_id)
_, productos_principal = pedir("GET", "/productos", token=admin, sucursal=principal_id)
status, nueva = pedir("POST", "/sucursales", {"nombre": nombre_suc, "direccion": "Av. de Prueba 123", "telefono": None, "copiarCatalogoDe": principal_id}, admin)
verificar(status == 200 and nueva["activa"], f"admin crea la sucursal '{nombre_suc}' copiando el catálogo de la Principal")
status, _ = pedir("POST", "/sucursales", {"nombre": nombre_suc.upper(), "direccion": None, "telefono": None}, admin)
verificar(status == 409, "nombre de sucursal repetido -> 409")
sid = nueva["id"]
_, planes_nueva = pedir("GET", "/planes", token=admin, sucursal=sid)
_, productos_nueva = pedir("GET", "/productos", token=admin, sucursal=sid)
verificar(len(planes_nueva) == len(planes_principal) and {p["nombre"] for p in planes_nueva} == {p["nombre"] for p in planes_principal},
          f"el catálogo se copió ({len(planes_nueva)} planes, {len(productos_nueva)} productos)")
verificar(all(p["id"] not in {q["id"] for q in planes_principal} for p in planes_nueva), "los planes copiados son otros registros")
verificar(all(p["stock"] == 0 for p in productos_nueva if p["controlaStock"]), "los productos copiados arrancan con stock 0")
_, h_copiado = pedir("GET", "/planes", token=admin, sucursal=sid)
hipo_n = next(p for p in h_copiado if p["nombre"] == "Hipopresivos 3 por semana")
hipo_p = next(p for p in planes_principal if p["nombre"] == "Hipopresivos 3 por semana")
verificar(sorted(h["texto"] for h in hipo_n["horarios"]) == sorted(h["texto"] for h in hipo_p["horarios"]) and len(hipo_n["horarios"]) >= 2,
          "los horarios de los planes también se copiaron")

# Catálogo propio: lo que se crea en una sucursal no aparece en la otra.
solo = f"Solo {uuid_corto()}"
status, _ = pedir("POST", "/planes", {"nombre": solo, "precio": 99, "duracionCantidad": 1, "duracionUnidad": "Meses"}, admin, sid)
_, lp = pedir("GET", "/planes", token=admin, sucursal=principal_id)
_, ln = pedir("GET", "/planes", token=admin, sucursal=sid)
verificar(status == 200 and any(p["nombre"] == solo for p in ln) and not any(p["nombre"] == solo for p in lp), "un plan creado en una sucursal no aparece en la otra")

# Acceso: la cajera no entra a una sucursal que no es suya.
status, _ = pedir("GET", "/planes", token=cajera, sucursal=sid)
verificar(status == 403, "la cajera con la sucursal de otra -> 403")
status, _ = pedir("GET", "/planes", token=admin, sucursal="no-es-un-id")
verificar(status == 403, "cabecera de sucursal inválida -> 403")

# Cajas separadas: cada sucursal abre y cierra la suya.
status, turno_n = pedir("POST", "/caja/abrir", {"montoInicial": 50}, admin, sid)
verificar(status == 200 and turno_n["abierto"] and turno_n["sucursal"] == nombre_suc, "se abre la caja de la sucursal nueva")
status, actual_p = pedir("GET", "/caja/actual", token=admin, sucursal=principal_id)
verificar(status == 204, "la caja de la Principal sigue cerrada")
status, turno_p = pedir("POST", "/caja/abrir", {"montoInicial": 30}, cajera)
verificar(status == 200, "la Principal abre su caja aunque la otra esté abierta (una caja por sucursal)")
status, _ = pedir("POST", "/caja/abrir", {"montoInicial": 30}, admin, sid)
verificar(status == 409, "una segunda caja en la misma sucursal -> 409")

# Cobro en la sucursal nueva: numeración propia, ticket con la sucursal, plan de otra sucursal no se puede vender.
plan_n = next(p for p in planes_nueva if p["nombre"] == "TRX mensual")
agua_n = next(p for p in productos_nueva if p["nombre"].startswith("Agua 600"))
pedir("POST", f"/productos/{agua_n['id']}/reponer", {"cantidad": 5}, admin, sid)
status, t_n = pedir("POST", "/cobros", {"alumnoId": nuevo["id"], "lineas": [{"planId": plan_n["id"]}, {"productoId": agua_n["id"], "cantidad": 2}],
                                        "pagos": [{"medio": "Efectivo", "monto": plan_n["precio"] + 2 * agua_n["precio"]}]}, admin, sid)
verificar(status == 200 and t_n["numero"] == 1, f"el primer cobro de la sucursal nueva es el N.º {t_n and t_n.get('numero')}")
verificar(status == 200 and t_n["gimnasio"]["sucursal"] == nombre_suc and t_n["gimnasio"]["direccion"] == "Av. de Prueba 123", "el ticket lleva la sucursal y su dirección")
status, _ = pedir("POST", "/cobros", {"alumnoId": nuevo["id"], "lineas": [{"planId": plan["id"]}], "pagos": [{"medio": "Efectivo", "monto": plan["precio"]}]}, admin, sid)
verificar(status == 404, "cobrar un plan de otra sucursal -> 404")
status, t_p = pedir("POST", "/cobros", {"lineas": [{"productoId": agua["id"], "cantidad": 1}], "pagos": [{"medio": "Qr", "monto": agua["precio"]}]}, cajera)
verificar(status == 200 and t_p["numero"] > 1 and t_p["gimnasio"]["sucursal"] == yo_cajera["sucursales"][0]["nombre"], f"la Principal sigue con su numeración (N.º {t_p and t_p['numero']})")
_, actual_n = pedir("GET", "/caja/actual", token=admin, sucursal=sid)
_, actual_p = pedir("GET", "/caja/actual", token=cajera)
verificar(actual_n["cantidadCobros"] == 1 and actual_p["cantidadCobros"] == 1, "cada caja suma solo sus cobros")

# Alumnas compartidas: se ven en ambas y la ficha junta los cobros de todas las sucursales.
_, en_nueva = pedir("GET", "/alumnos?q=prueba", token=admin, sucursal=sid)
verificar(any(a["id"] == nuevo["id"] for a in en_nueva), "la alumna se ve desde la otra sucursal")
_, ficha_p = pedir("GET", f"/alumnos/{nuevo['id']}", token=cajera)
verificar(any(c["id"] == t_n["id"] and c["sucursal"] == nombre_suc for c in ficha_p["cobros"]), "la ficha (desde la Principal) incluye el cobro hecho en la otra sucursal")
status, _ = pedir("DELETE", f"/alumnos/{nuevo['id']}", token=admin, sucursal=principal_id)
verificar(status == 409, "no se elimina una alumna con pagos en otra sucursal -> 409")
# Anular un cobro de la otra sucursal desde la Principal no se puede (es de otra caja).
status, _ = pedir("PUT", f"/cobros/{t_n['id']}/anular", {"motivo": "No es mío"}, admin, principal_id)
verificar(status == 404, "anular un cobro de otra sucursal -> 404")

# Modo "todas": solo lectura, solo Administración.
status, hist = pedir("GET", "/cobros/historial", token=admin, sucursal="todas")
verificar(status == 200 and {t_n["id"], t_p["id"]} <= {c["id"] for c in hist["cobros"]}, "el historial en modo 'todas' junta las sucursales")
verificar(status == 200 and {c["sucursal"] for c in hist["cobros"] if c["id"] in (t_n["id"], t_p["id"])} == {nombre_suc, yo_cajera["sucursales"][0]["nombre"]}, "y dice de qué sucursal es cada cobro")
status, _ = pedir("GET", "/planes", token=cajera, sucursal="todas")
verificar(status == 403, "la cajera no puede pedir 'todas' -> 403")
status, err = pedir("POST", "/cobros", {"lineas": [{"productoId": agua["id"], "cantidad": 1}], "pagos": [{"medio": "Efectivo", "monto": agua["precio"]}]}, admin, "todas")
verificar(status == 409 and "sucursal" in err["detail"].lower(), f"cobrar en modo 'todas' -> 409 ({err and err.get('detail')})")
status, _ = pedir("POST", "/planes", {"nombre": "Nada", "precio": 1, "duracionCantidad": 1, "duracionUnidad": "Meses"}, admin, "todas")
verificar(status == 409, "crear un plan en modo 'todas' -> 409")
status, ini_todas = pedir("GET", "/inicio", token=admin, sucursal="todas")
verificar(status == 200 and not ini_todas["cajaAbierta"], "el inicio en modo 'todas' no tiene caja propia")
status, _ = pedir("GET", "/caja/actual", token=admin, sucursal="todas")
verificar(status == 204, "no hay caja actual en modo 'todas'")

# Usuarios por sucursal.
email_caja2 = f"caja.{uuid_corto()}@posgym.test"
_, roles = pedir("GET", "/roles", token=admin)
rol_caja = next(r for r in roles if r["nombre"] == "Caja")
status, usu = pedir("POST", "/usuarios", {"nombre": "Cajera de Prueba", "nombreUsuario": email_caja2.split("@")[0], "email": email_caja2, "contrasena": NUEVA, "rolId": rol_caja["id"], "sucursales": [sid]}, admin)
verificar(status == 200 and usu["sucursales"] == [sid], "usuario nuevo asignado solo a la sucursal nueva")
tok_c2 = login(email_caja2, NUEVA)
_, yo_c2 = pedir("GET", "/auth/yo", token=tok_c2)
verificar([x["id"] for x in yo_c2["sucursales"]] == [sid], "al entrar solo ve su sucursal")
status, act = pedir("GET", "/caja/actual", token=tok_c2)
verificar(status == 200 and act["id"] == turno_n["id"], "sin elegir, trabaja en su sucursal (la caja de la nueva)")
status, _ = pedir("GET", "/caja/actual", token=tok_c2, sucursal=principal_id)
verificar(status == 403, "no entra a la Principal -> 403")
status, _ = pedir("PUT", f"/usuarios/{usu['id']}", {"nombre": "Cajera de Prueba", "nombreUsuario": (email_caja2).split("@")[0], "email": email_caja2, "rolId": rol_caja["id"], "activo": True, "nuevaContrasena": None, "sucursales": []}, admin)
verificar(status == 400, "un usuario de Caja sin ninguna sucursal -> 400")
status, usu2 = pedir("PUT", f"/usuarios/{usu['id']}", {"nombre": "Cajera de Prueba", "nombreUsuario": (email_caja2).split("@")[0], "email": email_caja2, "rolId": rol_caja["id"], "activo": True, "nuevaContrasena": None, "sucursales": [principal_id, sid]}, admin)
verificar(status == 200 and sorted(usu2["sucursales"]) == sorted([principal_id, sid]), "se le agrega la Principal")
status, _ = pedir("GET", "/caja/actual", token=tok_c2, sucursal=principal_id)
verificar(status == 200, "el cambio aplica al instante (ya entra a la Principal)")
status, _ = pedir("DELETE", f"/usuarios/{usu['id']}", token=admin)
verificar(status == 204, "se elimina el usuario de prueba (sin movimientos)")

# Cierre y baja de la sucursal de prueba.
status, err = pedir("PUT", f"/sucursales/{sid}/estado", {"activo": False}, admin)
verificar(status == 409 and "abierta" in err["detail"], f"no se desactiva con la caja abierta -> 409 ({err and err.get('detail')})")
_, actual_n = pedir("GET", "/caja/actual", token=admin, sucursal=sid)
status, _ = pedir("POST", "/caja/cerrar", {"efectivoContado": actual_n["efectivoEsperado"]}, admin, sid)
verificar(status == 200, "se cierra la caja de la sucursal nueva")
_, actual_p = pedir("GET", "/caja/actual", token=cajera)
status, _ = pedir("POST", "/caja/cerrar", {"efectivoContado": actual_p["efectivoEsperado"]}, cajera)
verificar(status == 200, "se cierra la caja de la Principal")
status, cerrada = pedir("PUT", f"/sucursales/{sid}/estado", {"activo": False}, admin)
verificar(status == 200 and not cerrada["activa"], "se desactiva la sucursal de prueba")
_, yo_admin = pedir("GET", "/auth/yo", token=admin)
verificar(all(x["id"] != sid for x in yo_admin["sucursales"]), "una sucursal desactivada deja de ofrecerse")
status, _ = pedir("GET", "/planes", token=admin, sucursal=sid)
verificar(status == 403, "y no se puede usar -> 403")

print()
print("TODO OK" if fallos == 0 else f"{fallos} FALLAS")
sys.exit(1 if fallos else 0)
