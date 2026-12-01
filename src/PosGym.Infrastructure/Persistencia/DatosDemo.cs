using PosGym.Application.Abstracciones;
using PosGym.Domain.Entidades;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace PosGym.Infrastructure.Persistencia;

public sealed class DatosDemoOpciones
{
    public const string Seccion = "DatosDemo";
    // Solo en desarrollo. En producción va en false y los gimnasios se dan de alta desde el panel.
    public bool Activar { get; set; }
    // Contraseña de prueba de los usuarios demo (sale de appsettings.Development.json).
    public string Contrasena { get; set; } = string.Empty;
    // Genera ~2 meses de historia (alumnos, cobros, turnos de caja). Solo para probar y para demos.
    public bool ConHistorial { get; set; }
}

// Carga un gimnasio de ejemplo la primera vez (base vacía). Los precios y nombres son inventados.
public sealed class DatosDemo(AppDbContext db, IHasherContrasenas hasher, IFechaLocal fecha, IOptions<DatosDemoOpciones> opciones, ILogger<DatosDemo> log)
{
    public const string EmailSuperAdmin = "super@posgym.test";
    public const string EmailAdmin = "laura@posgym.test";
    public const string EmailCajera = "caja@posgym.test";
    public const string EmailCajera2 = "caja2@posgym.test";

    public async Task CargarSiHaceFaltaAsync(CancellationToken ct)
    {
        var o = opciones.Value;
        if (!o.Activar) return;
        if (o.Contrasena.Length < 8) throw new InvalidOperationException("DatosDemo:Contrasena debe tener al menos 8 caracteres.");
        if (await db.Gimnasios.AnyAsync(ct)) return;

        var ahora = fecha.Ahora;
        var hoy = fecha.Hoy;
        var hash = hasher.Hashear(o.Contrasena);

        var gimnasio = Gimnasio.Crear("TRX Laura Gonzales", ahora);
        gimnasio.ActualizarDatos("TRX Laura Gonzales", null, "Santa Cruz de la Sierra", null);
        gimnasio.ActualizarComprobante(null, "¡Gracias por entrenar con nosotras!", 80, true);
        db.Gimnasios.Add(gimnasio);

        // Dos sucursales: la Principal (con toda la historia) y Equipetrol (con el catálogo copiado y la caja cerrada).
        var principal = Sucursal.Crear(Sucursal.NombrePrincipal, "Santa Cruz de la Sierra", null, ahora);
        principal.GimnasioId = gimnasio.Id;
        var equipetrol = Sucursal.Crear("Equipetrol", "Barrio Equipetrol, Santa Cruz de la Sierra", null, ahora.AddMinutes(1));
        equipetrol.GimnasioId = gimnasio.Id;
        db.Sucursales.AddRange(principal, equipetrol);

        var roles = Rol.Predeterminados(gimnasio.Id);
        db.Roles.AddRange(roles);
        db.Usuarios.Add(Usuario.CrearSuperAdmin("Soporte POS Gym", "super", EmailSuperAdmin, hash));
        var admin = Usuario.CrearDeGimnasio(gimnasio.Id, roles.First(r => r.EsSistema).Id, "Laura", "laura", EmailAdmin, hash);
        var cajera = Usuario.CrearDeGimnasio(gimnasio.Id, roles.First(r => r.Nombre == Rol.NombreCaja).Id, "Cajera turno mañana", "caja", EmailCajera, hash);
        var cajera2 = Usuario.CrearDeGimnasio(gimnasio.Id, roles.First(r => r.Nombre == Rol.NombreCaja).Id, "Cajera Equipetrol", "caja2", EmailCajera2, hash);
        db.Usuarios.Add(admin);
        db.Usuarios.Add(cajera);
        db.Usuarios.Add(cajera2);
        // La administración usa todas las sucursales; cada cajera, la suya.
        db.UsuariosSucursales.Add(new UsuarioSucursal { UsuarioId = cajera.Id, SucursalId = principal.Id });
        db.UsuariosSucursales.Add(new UsuarioSucursal { UsuarioId = cajera2.Id, SucursalId = equipetrol.Id });
        var planes = new Dictionary<string, Plan>();
        var disciplinas = new List<Disciplina>();
        var productos = new List<(Producto Producto, int? Stock)>();

        Disciplina NuevaDisciplina(string nombre, string? descripcion)
        {
            var disciplina = Disciplina.Crear(nombre, descripcion, Disciplina.DuracionPredeterminada, evitarChoques: true);
            disciplina.GimnasioId = gimnasio.Id;
            disciplina.SucursalId = principal.Id;
            db.Disciplinas.Add(disciplina);
            disciplinas.Add(disciplina);
            return disciplina;
        }

        // Horarios con la notación de los afiches: "LMV 7:00", "MJS 9:00", "MV 17:00 S 9:00" (M = martes, X = miércoles).
        Plan NuevoPlan(string nombre, decimal precio, int cantidad, UnidadDuracion unidad, Disciplina? disciplina, string? descripcion = null, params string[] horarios)
        {
            var plan = Plan.Crear(nombre, descripcion, precio, cantidad, unidad, disciplina?.Id);
            plan.DefinirHorarios(horarios.Select(h => ((Guid?)null, (IReadOnlyCollection<Sesion>)Sesiones(h))).ToList());
            plan.GimnasioId = gimnasio.Id;
            plan.SucursalId = principal.Id;
            db.Planes.Add(plan);
            planes[nombre] = plan;
            return plan;
        }

        // Precios y horarios de los afiches de TRX Laura Gonzales (noviembre 2026). TRX y Bungee: horario libre (sin datos aún).
        var dTrx = NuevaDisciplina("TRX", "Entrenamiento en suspensión");
        var dHipo = NuevaDisciplina("Hipopresivos", "Fortalece tu centro, transforma tu bienestar");
        var dEmbarazo = NuevaDisciplina("Embarazo", "Espacio de la Mamá que Entrena");
        var dPostparto = NuevaDisciplina("Postparto", "Core y suelo pélvico después del parto");
        var dBungee = NuevaDisciplina("Bungee workout", null);

        var trx = NuevoPlan("TRX mensual", 300, 1, UnidadDuracion.Meses, dTrx);
        NuevoPlan("TRX trimestral", 800, 3, UnidadDuracion.Meses, dTrx);
        var adolescentes = NuevoPlan("TRX adolescentes", 250, 1, UnidadDuracion.Meses, dTrx);
        var hipopresivos = NuevoPlan("Hipopresivos 3 por semana", 300, 1, UnidadDuracion.Meses, dHipo, null, "LXV 7:00", "LXV 9:00", "LXV 12:30", "LMJ 11:00");
        NuevoPlan("Hipopresivos 2 por semana", 200, 1, UnidadDuracion.Meses, dHipo, null, "XV 18:00");
        var embarazo = NuevoPlan("Embarazo", 480, 1, UnidadDuracion.Meses, dEmbarazo, "3 clases por semana",
            "LXV 8:00", "LXV 9:00", "LXV 10:00", "LMJ 17:00", "LMJ 18:00", "LMJ 19:00");
        var postparto = NuevoPlan("Postparto", 480, 1, UnidadDuracion.Meses, dPostparto, "3 clases por semana", "MJS 9:00", "MJV 10:00", "XV 17:00 S 9:00");
        NuevoPlan("Bungee workout", 350, 1, UnidadDuracion.Meses, dBungee);
        NuevoPlan("Reto 21 días", 200, 21, UnidadDuracion.Dias, null, "Entrenar 21 días seguidos");

        foreach (var (nombre, precio, categoria, stock) in new (string, decimal, string, int?)[]
                 {
                     ("Agua 600 ml", 5m, "Bebidas", 24), ("Bebida isotónica", 12m, "Bebidas", 10), ("Agua con gas", 6m, "Bebidas", 2),
                     ("Barra de proteína", 15m, "Snacks", 12), ("Mix de frutos secos", 10m, "Snacks", 8),
                     ("Batido de proteína", 25m, "Suplementos", null), ("Creatina (porción)", 8m, "Suplementos", null),
                     ("Toalla TRX", 40m, "Accesorios", 5), ("Polera TRX Laura", 90m, "Accesorios", 0),
                 })
        {
            var producto = Producto.Crear(nombre, precio, categoria);
            if (stock is { } unidades) producto.AjustarStock(true, unidades);
            producto.GimnasioId = gimnasio.Id;
            producto.SucursalId = principal.Id;
            db.Productos.Add(producto);
            productos.Add((producto, stock));
        }

        // Equipetrol arranca con el mismo catálogo y precios (copiado); cada sucursal lleva su stock: aquí, unas unidades de cada uno.
        var disciplinasEquipetrol = new Dictionary<Guid, Disciplina>();
        foreach (var disciplina in disciplinas)
        {
            var copia = disciplina.Copiar();
            copia.GimnasioId = gimnasio.Id;
            copia.SucursalId = equipetrol.Id;
            disciplinasEquipetrol[disciplina.Id] = copia;
            db.Disciplinas.Add(copia);
        }
        foreach (var plan in planes.Values.ToList())
        {
            var copia = plan.Copiar(plan.DisciplinaId is { } d ? disciplinasEquipetrol[d].Id : null);
            copia.GimnasioId = gimnasio.Id;
            copia.SucursalId = equipetrol.Id;
            db.Planes.Add(copia);
        }
        foreach (var (producto, stock) in productos)
        {
            var copia = producto.Copiar();
            if (stock is not null) copia.AjustarStock(true, Math.Min(stock.Value, 6));
            copia.GimnasioId = gimnasio.Id;
            copia.SucursalId = equipetrol.Id;
            db.Productos.Add(copia);
        }

        if (o.ConHistorial)
        {
            // Dos meses de historia. Durante la simulación hay stock de sobra (salvo lo agotado) y al final se deja
            // el stock "de hoy" de la lista de arriba, para que el punto de venta muestre bajos y agotados.
            foreach (var (producto, stock) in productos.Where(x => x.Stock > 0)) producto.AjustarStock(true, 10_000);
            var generador = new GeneradorHistorial(gimnasio.Id, principal.Id, admin, cajera, planes, productos.Select(x => x.Producto).ToList(), hoy);
            generador.Generar(ahora);
            foreach (var (producto, stock) in productos.Where(x => x.Stock is not null)) producto.AjustarStock(true, stock!.Value);

            db.Alumnos.AddRange(generador.Alumnos);
            db.TurnosCaja.AddRange(generador.Turnos);
            db.Cobros.AddRange(generador.Cobros);
            db.EgresosCaja.AddRange(generador.Egresos);
            await db.SaveChangesAsync(ct);
            // El correlativo sigue después del último cobro generado.
            await db.Database.ExecuteSqlAsync($"UPDATE posgym.sucursales SET ultimo_numero_cobro = {generador.UltimoNumero} WHERE id = {principal.Id}", ct);
            log.LogInformation("Datos demo con historial: {Alumnos} alumnos, {Cobros} cobros en {Turnos} turnos.",
                generador.Alumnos.Count, generador.Cobros.Count, generador.Turnos.Count);
            return;
        }

        // Sin historial: alumnos sueltos en distintos estados, para que la demo muestre de todo.
        void NuevoAlumno(string nombre, string ci, string telefono, Plan? plan, int diasDesdeQuePago)
        {
            var alumno = Alumno.Crear(nombre, ci, telefono, null, null, null, null, ahora);
            alumno.GimnasioId = gimnasio.Id;
            if (plan is not null) alumno.AplicarMembresia(plan, plan.Horarios.FirstOrDefault(), hoy.AddDays(-diasDesdeQuePago));
            db.Alumnos.Add(alumno);
        }

        NuevoAlumno("María Fernanda Rojas", "7845123", "70011223", trx, 5);
        NuevoAlumno("Carla Justiniano", "6512398", "70022334", embarazo, 27);
        NuevoAlumno("Daniela Suárez", "8123456", "70033445", postparto, 40);
        NuevoAlumno("Lucía Vaca", "5987412", "70044556", hipopresivos, 12);
        NuevoAlumno("Valeria Antelo", "9234567", "70055667", trx, 29);
        NuevoAlumno("Sofía Cuéllar", "7456321", "70066778", adolescentes, 2);
        NuevoAlumno("Andrea Paz", "6874512", "70077889", trx, 35);
        NuevoAlumno("Gabriela Ribera", "8564231", "70088990", null, 0);

        await db.SaveChangesAsync(ct);
        log.LogInformation("Datos demo cargados: gimnasio '{Gimnasio}' con planes, productos y alumnos de ejemplo.", gimnasio.Nombre);
    }

    // "LXV 7:00" -> lunes, miércoles y viernes a las 7:00. Varios grupos: "XV 17:00 S 9:00".
    internal static List<Sesion> Sesiones(string texto)
    {
        var dias = new Dictionary<char, DayOfWeek>
        {
            ['L'] = DayOfWeek.Monday, ['M'] = DayOfWeek.Tuesday, ['X'] = DayOfWeek.Wednesday, ['J'] = DayOfWeek.Thursday,
            ['V'] = DayOfWeek.Friday, ['S'] = DayOfWeek.Saturday, ['D'] = DayOfWeek.Sunday,
        };
        var partes = texto.Split(' ');
        var sesiones = new List<Sesion>();
        for (var i = 0; i < partes.Length; i += 2)
        {
            var hora = TimeOnly.ParseExact(partes[i + 1], "H:mm");
            sesiones.AddRange(partes[i].Select(c => new Sesion(dias[c], hora)));
        }
        return sesiones;
    }
}
