using PosGym.Domain.Entidades;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace PosGym.Infrastructure.Persistencia;

internal sealed class GimnasioConfiguracion : IEntityTypeConfiguration<Gimnasio>
{
    public void Configure(EntityTypeBuilder<Gimnasio> b)
    {
        b.ToTable("gimnasios");
        b.Property(x => x.Nombre).HasMaxLength(120);
        b.Property(x => x.Nit).HasMaxLength(20);
        b.Property(x => x.Direccion).HasMaxLength(200);
        b.Property(x => x.Telefono).HasMaxLength(30);
        b.Property(x => x.EncabezadoTicket).HasMaxLength(200);
        b.Property(x => x.PieTicket).HasMaxLength(200);
        b.Property(x => x.ColorMarca).HasMaxLength(7).HasDefaultValue(Gimnasio.ColorPredeterminado);
        b.Property(x => x.Tema).HasDefaultValue(TemaApariencia.Automatico);
        b.Property(x => x.AnchoTicketMm).HasDefaultValue(80);
        b.Property(x => x.MostrarVigenciaEnTicket).HasDefaultValue(true);
    }
}

internal sealed class SucursalConfiguracion : IEntityTypeConfiguration<Sucursal>
{
    public void Configure(EntityTypeBuilder<Sucursal> b)
    {
        b.ToTable("sucursales");
        b.Property(x => x.Nombre).HasMaxLength(80);
        b.Property(x => x.Direccion).HasMaxLength(200);
        b.Property(x => x.Telefono).HasMaxLength(30);
        b.HasOne<Gimnasio>().WithMany().HasForeignKey(x => x.GimnasioId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.GimnasioId, x.Nombre }).IsUnique();
    }
}

internal sealed class UsuarioSucursalConfiguracion : IEntityTypeConfiguration<UsuarioSucursal>
{
    public void Configure(EntityTypeBuilder<UsuarioSucursal> b)
    {
        b.ToTable("usuarios_sucursales");
        b.HasKey(x => new { x.UsuarioId, x.SucursalId });
        b.Property(x => x.UsuarioId).ValueGeneratedNever();
        b.Property(x => x.SucursalId).ValueGeneratedNever();
        b.HasOne<Usuario>().WithMany().HasForeignKey(x => x.UsuarioId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<Sucursal>().WithMany().HasForeignKey(x => x.SucursalId).OnDelete(DeleteBehavior.Cascade);
        b.HasIndex(x => x.SucursalId);
    }
}

internal sealed class UsuarioConfiguracion : IEntityTypeConfiguration<Usuario>
{
    public void Configure(EntityTypeBuilder<Usuario> b)
    {
        b.ToTable("usuarios");
        b.Property(x => x.Nombre).HasMaxLength(80);
        b.Property(x => x.NombreUsuario).HasMaxLength(30);
        b.Property(x => x.Email).HasMaxLength(120);
        b.Property(x => x.HashContrasena).HasMaxLength(100);
        b.HasIndex(x => x.NombreUsuario).IsUnique();
        b.HasIndex(x => x.Email).IsUnique();
        b.Ignore(x => x.EsSuperAdmin);
        b.HasOne<Gimnasio>().WithMany().HasForeignKey(x => x.GimnasioId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Rol>().WithMany().HasForeignKey(x => x.RolId).OnDelete(DeleteBehavior.Restrict);
        // Usuario de gimnasio ⇔ tiene rol; superadministrador ⇔ sin gimnasio y sin rol.
        b.ToTable(t => t.HasCheckConstraint("ck_usuarios_rol_segun_gimnasio", "(gimnasio_id IS NULL) = (rol_id IS NULL)"));
    }
}

internal sealed class RolConfiguracion : IEntityTypeConfiguration<Rol>
{
    public void Configure(EntityTypeBuilder<Rol> b)
    {
        b.ToTable("roles");
        b.Property(x => x.Nombre).HasMaxLength(60);
        b.Property(x => x.Descripcion).HasMaxLength(200);
        // Los permisos van como arreglo de texto de Postgres (text[]), en el campo privado de la entidad.
        b.Ignore(x => x.Permisos);
        b.Property<List<string>>("_permisos").HasColumnName("permisos").HasColumnType("text[]");
        b.HasOne<Gimnasio>().WithMany().HasForeignKey(x => x.GimnasioId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.GimnasioId, x.Nombre }).IsUnique();
        // Un solo rol del sistema (Administración) por gimnasio.
        b.HasIndex(x => x.GimnasioId).IsUnique().HasFilter("es_sistema").HasDatabaseName("ux_roles_un_sistema");
    }
}

internal sealed class AlumnoConfiguracion : IEntityTypeConfiguration<Alumno>
{
    public void Configure(EntityTypeBuilder<Alumno> b)
    {
        b.ToTable("alumnos");
        b.Property(x => x.Nombre).HasMaxLength(120);
        b.Property(x => x.Ci).HasMaxLength(20);
        b.Property(x => x.Telefono).HasMaxLength(30);
        b.Property(x => x.Email).HasMaxLength(120);
        b.Property(x => x.RazonSocial).HasMaxLength(120);
        b.Property(x => x.Nit).HasMaxLength(20);
        b.Property(x => x.Notas).HasMaxLength(500);
        b.Property(x => x.PlanActualNombre).HasMaxLength(80);
        b.HasOne<Gimnasio>().WithMany().HasForeignKey(x => x.GimnasioId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.GimnasioId, x.Ci }).IsUnique().HasFilter("ci IS NOT NULL");
        b.HasIndex(x => new { x.GimnasioId, x.VigenteHasta });
        b.HasIndex(x => new { x.GimnasioId, x.Nombre });
        b.HasMany(x => x.Membresias).WithOne().HasForeignKey(m => m.AlumnoId).OnDelete(DeleteBehavior.Cascade);
        b.Navigation(x => x.Membresias).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class MembresiaConfiguracion : IEntityTypeConfiguration<Membresia>
{
    public void Configure(EntityTypeBuilder<Membresia> b)
    {
        b.ToTable("membresias");
        // El Id lo pone el dominio: así EF sabe que una membresía nueva, agregada al alumno ya cargado, es un alta y no una edición.
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.PlanNombre).HasMaxLength(80);
        b.Property(x => x.HorarioTexto).HasMaxLength(200);
        b.HasOne<Gimnasio>().WithMany().HasForeignKey(x => x.GimnasioId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Disciplina>().WithMany().HasForeignKey(x => x.DisciplinaId).OnDelete(DeleteBehavior.Restrict);
        // Una vigencia por alumno y disciplina (también una sola "general", sin disciplina).
        b.HasIndex(x => new { x.AlumnoId, x.DisciplinaId }).IsUnique().AreNullsDistinct(false);
        b.HasIndex(x => new { x.GimnasioId, x.VigenteHasta });
    }
}

internal sealed class PeriodoImportadoConfiguracion : IEntityTypeConfiguration<PeriodoImportado>
{
    public void Configure(EntityTypeBuilder<PeriodoImportado> b)
    {
        b.ToTable("periodos_importados");
        b.Property(x => x.PlanNombre).HasMaxLength(80);
        b.Property(x => x.HorarioTexto).HasMaxLength(200);
        b.HasOne<Gimnasio>().WithMany().HasForeignKey(x => x.GimnasioId).OnDelete(DeleteBehavior.Restrict);
        // Borrar un alumno cargado por error también borra lo que se le importó.
        b.HasOne<Alumno>().WithMany().HasForeignKey(x => x.AlumnoId).OnDelete(DeleteBehavior.Cascade);
        b.HasIndex(x => x.AlumnoId);
    }
}

internal sealed class DisciplinaConfiguracion : IEntityTypeConfiguration<Disciplina>
{
    public void Configure(EntityTypeBuilder<Disciplina> b)
    {
        b.ToTable("disciplinas");
        b.Property(x => x.Nombre).HasMaxLength(60);
        b.Property(x => x.Descripcion).HasMaxLength(200);
        b.Property(x => x.DuracionClaseMinutos).HasDefaultValue(Disciplina.DuracionPredeterminada);
        b.Property(x => x.EvitarChoques).HasDefaultValue(true);
        b.HasOne<Gimnasio>().WithMany().HasForeignKey(x => x.GimnasioId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Sucursal>().WithMany().HasForeignKey(x => x.SucursalId).OnDelete(DeleteBehavior.Restrict);
        // Cada sucursal tiene su catálogo: el nombre no se repite dentro de la sucursal (sí entre sucursales).
        b.HasIndex(x => new { x.SucursalId, x.Nombre }).IsUnique();
    }
}

internal sealed class HorarioConfiguracion : IEntityTypeConfiguration<Horario>
{
    public void Configure(EntityTypeBuilder<Horario> b)
    {
        b.ToTable("horarios");
        // El Id lo pone el dominio: así EF sabe que un horario nuevo, agregado al plan ya cargado, es un alta y no una edición.
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.SesionesTexto).HasColumnName("sesiones").HasMaxLength(200);
        b.Ignore(x => x.Sesiones);
        b.Ignore(x => x.Texto);
    }
}

internal sealed class BannerConfiguracion : IEntityTypeConfiguration<Banner>
{
    public void Configure(EntityTypeBuilder<Banner> b)
    {
        b.ToTable("banners");
        b.Property(x => x.Titulo).HasMaxLength(80);
        b.HasOne<Gimnasio>().WithMany().HasForeignKey(x => x.GimnasioId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Sucursal>().WithMany().HasForeignKey(x => x.SucursalId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => x.SucursalId);
    }
}

internal sealed class OfertaConfiguracion : IEntityTypeConfiguration<Oferta>
{
    public void Configure(EntityTypeBuilder<Oferta> b)
    {
        b.ToTable("ofertas");
        b.Property(x => x.Nombre).HasMaxLength(80);
        b.Property(x => x.Descripcion).HasMaxLength(300);
        b.HasOne<Gimnasio>().WithMany().HasForeignKey(x => x.GimnasioId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Sucursal>().WithMany().HasForeignKey(x => x.SucursalId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => x.SucursalId);
    }
}

internal sealed class PlanConfiguracion : IEntityTypeConfiguration<Plan>
{
    public void Configure(EntityTypeBuilder<Plan> b)
    {
        b.ToTable("planes");
        b.Property(x => x.Nombre).HasMaxLength(80);
        b.Property(x => x.Descripcion).HasMaxLength(200);
        b.Property(x => x.CodigoProductoSin).HasMaxLength(20);
        b.Property(x => x.DetalleHorario).HasMaxLength(100);
        b.Ignore(x => x.DuracionTexto);
        b.HasOne<Gimnasio>().WithMany().HasForeignKey(x => x.GimnasioId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Disciplina>().WithMany().HasForeignKey(x => x.DisciplinaId).OnDelete(DeleteBehavior.Restrict);
        b.HasMany(x => x.Horarios).WithOne().HasForeignKey(h => h.PlanId).OnDelete(DeleteBehavior.Cascade);
        b.Navigation(x => x.Horarios).UsePropertyAccessMode(PropertyAccessMode.Field);
        b.HasOne<Sucursal>().WithMany().HasForeignKey(x => x.SucursalId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => x.GimnasioId);
        b.HasIndex(x => x.SucursalId);
    }
}

internal sealed class ProductoConfiguracion : IEntityTypeConfiguration<Producto>
{
    public void Configure(EntityTypeBuilder<Producto> b)
    {
        b.ToTable("productos");
        b.Property(x => x.Nombre).HasMaxLength(80);
        b.Property(x => x.Categoria).HasMaxLength(40);
        b.Property(x => x.CodigoProductoSin).HasMaxLength(20);
        b.Ignore(x => x.Agotado);
        b.ToTable(t => t.HasCheckConstraint("ck_productos_stock_no_negativo", "stock >= 0"));
        // Concurrencia optimista con la columna de sistema xmin de Postgres: si alguien ajusta el stock
        // mientras otra persona vende, el segundo en guardar recibe un 409 en vez de pisar el dato.
        b.Property<uint>("Version").HasColumnName("xmin").HasColumnType("xid").ValueGeneratedOnAddOrUpdate().IsConcurrencyToken();
        b.HasOne<Gimnasio>().WithMany().HasForeignKey(x => x.GimnasioId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Sucursal>().WithMany().HasForeignKey(x => x.SucursalId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => x.GimnasioId);
        b.HasIndex(x => x.SucursalId);
    }
}

internal sealed class TurnoCajaConfiguracion : IEntityTypeConfiguration<TurnoCaja>
{
    public void Configure(EntityTypeBuilder<TurnoCaja> b)
    {
        b.ToTable("turnos_caja");
        b.Property(x => x.AbiertoPorNombre).HasMaxLength(80);
        b.Property(x => x.CerradoPorNombre).HasMaxLength(80);
        b.Property(x => x.Observacion).HasMaxLength(300);
        b.Ignore(x => x.EstaAbierto);
        b.Ignore(x => x.Total);
        b.Ignore(x => x.EfectivoEsperado);
        b.Ignore(x => x.Diferencia);
        b.HasOne<Gimnasio>().WithMany().HasForeignKey(x => x.GimnasioId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Sucursal>().WithMany().HasForeignKey(x => x.SucursalId).OnDelete(DeleteBehavior.Restrict);
        // Una sola caja abierta por sucursal: la base lo garantiza aunque dos personas abran a la vez.
        b.HasIndex(x => x.SucursalId).IsUnique().HasFilter("cerrado_en IS NULL").HasDatabaseName("ux_turnos_caja_una_abierta");
        b.HasIndex(x => new { x.SucursalId, x.AbiertoEn });
    }
}

internal sealed class EgresoCajaConfiguracion : IEntityTypeConfiguration<EgresoCaja>
{
    public void Configure(EntityTypeBuilder<EgresoCaja> b)
    {
        b.ToTable("egresos_caja");
        b.Property(x => x.Concepto).HasMaxLength(120);
        b.Property(x => x.UsuarioNombre).HasMaxLength(80);
        b.Property(x => x.AnuladoPorNombre).HasMaxLength(80);
        b.HasOne<Gimnasio>().WithMany().HasForeignKey(x => x.GimnasioId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Sucursal>().WithMany().HasForeignKey(x => x.SucursalId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<TurnoCaja>().WithMany().HasForeignKey(x => x.TurnoCajaId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Usuario>().WithMany().HasForeignKey(x => x.UsuarioId).OnDelete(DeleteBehavior.Restrict);
        b.ToTable(t => t.HasCheckConstraint("ck_egresos_caja_monto_positivo", "monto > 0"));
        b.HasIndex(x => x.TurnoCajaId);
    }
}

internal sealed class CobroConfiguracion : IEntityTypeConfiguration<Cobro>
{
    public void Configure(EntityTypeBuilder<Cobro> b)
    {
        b.ToTable("cobros");
        b.Property(x => x.UsuarioNombre).HasMaxLength(80);
        b.Property(x => x.AlumnoNombre).HasMaxLength(120);
        b.Property(x => x.DescuentoMotivo).HasMaxLength(80);
        b.Property(x => x.FacturaRazonSocial).HasMaxLength(120);
        b.Property(x => x.FacturaNit).HasMaxLength(20);
        b.Property(x => x.NumeroFactura).HasMaxLength(30);
        b.Property(x => x.AnuladoPorNombre).HasMaxLength(80);
        b.Property(x => x.MotivoAnulacion).HasMaxLength(200);
        b.Property(x => x.DescuentoValor).HasPrecision(12, 2);

        b.HasOne<Gimnasio>().WithMany().HasForeignKey(x => x.GimnasioId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Sucursal>().WithMany().HasForeignKey(x => x.SucursalId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<TurnoCaja>().WithMany().HasForeignKey(x => x.TurnoCajaId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Alumno>().WithMany().HasForeignKey(x => x.AlumnoId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Usuario>().WithMany().HasForeignKey(x => x.UsuarioId).OnDelete(DeleteBehavior.Restrict);

        b.HasMany(x => x.Lineas).WithOne().HasForeignKey(l => l.CobroId).OnDelete(DeleteBehavior.Cascade);
        b.HasMany(x => x.Pagos).WithOne().HasForeignKey(p => p.CobroId).OnDelete(DeleteBehavior.Cascade);
        b.Navigation(x => x.Lineas).UsePropertyAccessMode(PropertyAccessMode.Field);
        b.Navigation(x => x.Pagos).UsePropertyAccessMode(PropertyAccessMode.Field);

        // Cada sucursal lleva su propio talonario de tickets.
        b.HasIndex(x => new { x.SucursalId, x.Numero }).IsUnique();
        b.HasIndex(x => new { x.GimnasioId, x.Fecha });
        b.HasIndex(x => new { x.SucursalId, x.Fecha });
        b.HasIndex(x => x.TurnoCajaId);
        b.HasIndex(x => x.AlumnoId);
        // Deudas pendientes: se buscan seguido (barra lateral, cobrar, ficha).
        b.HasIndex(x => new { x.GimnasioId, x.EsDeuda, x.Saldo }).HasFilter("es_deuda AND NOT anulado AND saldo > 0");
        b.ToTable(t => t.HasCheckConstraint("ck_cobros_saldo", "saldo >= 0 AND saldo <= total"));
    }
}

internal sealed class CobroLineaConfiguracion : IEntityTypeConfiguration<CobroLinea>
{
    public void Configure(EntityTypeBuilder<CobroLinea> b)
    {
        b.ToTable("cobro_lineas");
        b.Property(x => x.Descripcion).HasMaxLength(120);
        b.Property(x => x.HorarioTexto).HasMaxLength(200);
        // Sin clave foránea a horarios ni disciplinas: el historial no depende de que sigan existiendo.
        b.HasOne<Plan>().WithMany().HasForeignKey(x => x.PlanId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Producto>().WithMany().HasForeignKey(x => x.ProductoId).OnDelete(DeleteBehavior.Restrict);
        // Cada línea es exactamente una cosa: un plan, un producto o el pago de una deuda.
        b.ToTable(t => t.HasCheckConstraint("ck_cobro_lineas_plan_o_producto",
            "(plan_id IS NOT NULL)::int + (producto_id IS NOT NULL)::int + (deuda_cobro_id IS NOT NULL)::int = 1"));
        b.HasOne<Cobro>().WithMany().HasForeignKey(x => x.DeudaCobroId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => x.DeudaCobroId);
    }
}

internal sealed class CobroPagoConfiguracion : IEntityTypeConfiguration<CobroPago>
{
    public void Configure(EntityTypeBuilder<CobroPago> b)
    {
        b.ToTable("cobro_pagos");
        b.ToTable(t => t.HasCheckConstraint("ck_cobro_pagos_monto_positivo", "monto > 0"));
    }
}
