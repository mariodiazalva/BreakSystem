using System;
using System.Collections.Generic;
using BreakSystem.Web.Models;
using Microsoft.EntityFrameworkCore;

namespace BreakSystem.Web.Data;

public partial class ApplicationDbContext : DbContext
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    public virtual DbSet<Conyuge> Conyuges { get; set; }

    public virtual DbSet<Documento> Documentos { get; set; }

    public virtual DbSet<EstadosExpediente> EstadosExpedientes { get; set; }

    public virtual DbSet<Expediente> Expedientes { get; set; }

    public virtual DbSet<Historiale> Historiales { get; set; }

    public virtual DbSet<Pago> Pagos { get; set; }

    public virtual DbSet<Role> Roles { get; set; }

    public virtual DbSet<TiposDocumento> TiposDocumentos { get; set; }

    public virtual DbSet<TiposPago> TiposPagos { get; set; }

    public virtual DbSet<Usuario> Usuarios { get; set; }

    public virtual DbSet<DocumentoPendienteAprobacion> DocumentosPendientesAprobacion { get; set; }

    public virtual DbSet<DocumentoVersion> DocumentoVersiones { get; set; }

    public virtual DbSet<TipoExpediente> TiposExpediente { get; set; }

    public virtual DbSet<EventoCalendario> EventosCalendario { get; set; }

    public virtual DbSet<Notificacion> Notificaciones { get; set; }

    public virtual DbSet<PasswordResetToken> PasswordResetTokens { get; set; }

    public virtual DbSet<UserSession> UserSessions { get; set; }

    public virtual DbSet<AuditoriaGlobal> AuditoriaGlobal { get; set; }

    public virtual DbSet<RecordatorioEmail> RecordatoriosEmail { get; set; }

    public virtual DbSet<Tenant> Tenants { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Conyuge>(entity =>
        {
            entity.HasKey(e => e.IdConyuge).HasName("PK__Conyuges__D85DA099F8B9D0DD");

            entity.HasIndex(e => e.IdExpediente, "IX_Conyuges_IdExpediente");

            entity.HasIndex(e => e.Dni, "UQ__Conyuges__C035B8DDDC2AD83B").IsUnique();

            entity.Property(e => e.Activo).HasDefaultValue(true);
            entity.Property(e => e.Correo)
                .HasMaxLength(100)
                .IsUnicode(false);
            entity.Property(e => e.Direccion)
                .HasMaxLength(200)
                .IsUnicode(false);
            entity.Property(e => e.Dni)
                .HasMaxLength(8)
                .IsUnicode(false)
                .HasColumnName("DNI");
            entity.Property(e => e.Nombres)
                .HasMaxLength(150)
                .IsUnicode(false);

            entity.HasOne(d => d.IdExpedienteNavigation).WithMany(p => p.Conyuges)
                .HasForeignKey(d => d.IdExpediente)
                .HasConstraintName("FK_Conyuges_Expedientes");
        });

        modelBuilder.Entity<Documento>(entity =>
        {
            entity.HasKey(e => e.IdDocumento).HasName("PK__Document__E5207347B5876CBD");

            entity.HasIndex(e => e.IdExpediente, "IX_Documentos_IdExpediente");

            entity.Property(e => e.Activo).HasDefaultValue(true);
            entity.Property(e => e.FechaCarga)
                .HasDefaultValueSql("CURRENT_TIMESTAMP");
            entity.Property(e => e.NombreArchivo)
                .HasMaxLength(150)
                .IsUnicode(false);
            entity.Property(e => e.RutaArchivo)
                .HasMaxLength(255)
                .IsUnicode(false);

            entity.HasOne(d => d.IdExpedienteNavigation).WithMany(p => p.Documentos)
                .HasForeignKey(d => d.IdExpediente)
                .HasConstraintName("FK_Documentos_Expedientes");

            entity.HasOne(d => d.IdTipoDocumentoNavigation).WithMany(p => p.Documentos)
                .HasForeignKey(d => d.IdTipoDocumento)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Documentos_Tipos");
        });

        modelBuilder.Entity<EstadosExpediente>(entity =>
        {
            entity.HasKey(e => e.IdEstado).HasName("PK__EstadosE__FBB0EDC18E18F8C0");

            entity.ToTable("EstadosExpediente");

            entity.HasIndex(e => e.NombreEstado, "UQ__EstadosE__6CE506153E823437").IsUnique();

            entity.Property(e => e.Activo).HasDefaultValue(true);
            entity.Property(e => e.NombreEstado)
                .HasMaxLength(50)
                .IsUnicode(false);
        });

        modelBuilder.Entity<Expediente>(entity =>
        {
            entity.HasKey(e => e.IdExpediente).HasName("PK__Expedien__101235DA79D7CB15");

            entity.HasIndex(e => e.IdUsuarioCreador, "IX_Expedientes_IdUsuario");
            entity.HasIndex(e => e.IdUsuarioCliente, "IX_Expedientes_IdUsuarioCliente");
            entity.HasIndex(e => e.IdTipoExpediente, "IX_Expedientes_IdTipoExpediente");
            entity.HasIndex(e => e.IdTenant, "IX_Expedientes_IdTenant");

            entity.HasIndex(e => e.CodigoExpediente, "UQ__Expedien__A3BB5CC66BB78B8B").IsUnique();

            entity.Property(e => e.Activo).HasDefaultValue(true);
            entity.Property(e => e.CodigoExpediente)
                .HasMaxLength(20)
                .IsUnicode(false);
            entity.Property(e => e.Descripcion)
                .HasMaxLength(800)
                .IsUnicode(false);
            entity.Property(e => e.FechaRegistro)
                .HasDefaultValueSql("CURRENT_TIMESTAMP");
            entity.Property(e => e.IdTenant).HasDefaultValue(1);

            entity.HasOne(d => d.IdEstadoNavigation).WithMany(p => p.Expedientes)
                .HasForeignKey(d => d.IdEstado)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Expedientes_Estados");

            entity.HasOne(d => d.IdUsuarioCreadorNavigation).WithMany(p => p.Expedientes)
                .HasForeignKey(d => d.IdUsuarioCreador)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Expedientes_Usuarios");

            entity.HasOne(d => d.IdUsuarioClienteNavigation)
                .WithMany()
                .HasForeignKey(d => d.IdUsuarioCliente)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName("FK_Expedientes_UsuariosCliente");

            entity.HasOne(d => d.IdTenantNavigation)
                .WithMany(p => p.Expedientes)
                .HasForeignKey(d => d.IdTenant)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Expedientes_Tenants");

            entity.HasOne(d => d.TipoExpediente)
                .WithMany(p => p.Expedientes)
                .HasForeignKey(d => d.IdTipoExpediente)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Expedientes_TiposExpediente");
        });

        modelBuilder.Entity<Historiale>(entity =>
        {
            entity.HasKey(e => e.IdHistorial).HasName("PK__Historia__9CC7DBB427FCD4A3");

            entity.HasIndex(e => e.IdExpediente, "IX_Historiales_IdExpediente");

            entity.Property(e => e.Accion)
                .HasMaxLength(200)
                .IsUnicode(false);
            entity.Property(e => e.Fecha)
                .HasDefaultValueSql("CURRENT_TIMESTAMP");

            entity.HasOne(d => d.IdExpedienteNavigation).WithMany(p => p.Historiales)
                .HasForeignKey(d => d.IdExpediente)
                .HasConstraintName("FK_Historiales_Expedientes");

            entity.HasOne(d => d.IdUsuarioNavigation).WithMany(p => p.Historiales)
                .HasForeignKey(d => d.IdUsuario)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Historiales_Usuarios");
        });

        modelBuilder.Entity<Pago>(entity =>
        {
            entity.HasKey(e => e.IdPago).HasName("PK__Pagos__FC851A3AD56A9016");

            entity.HasIndex(e => e.IdExpediente, "IX_Pagos_IdExpediente");

            entity.HasIndex(e => new { e.IdExpediente, e.IdTipoPago }, "UQ_Pago_Unico").IsUnique();

            entity.Property(e => e.Activo).HasDefaultValue(true);
            entity.Property(e => e.CodigoVoucher)
                .HasMaxLength(50)
                .IsUnicode(false);
            entity.Property(e => e.FechaPago)
                .HasDefaultValueSql("CURRENT_TIMESTAMP");
            entity.Property(e => e.Monto).HasColumnType("decimal(10, 2)");

            entity.HasOne(d => d.IdExpedienteNavigation).WithMany(p => p.Pagos)
                .HasForeignKey(d => d.IdExpediente)
                .HasConstraintName("FK_Pagos_Expedientes");

            entity.HasOne(d => d.IdTipoPagoNavigation).WithMany(p => p.Pagos)
                .HasForeignKey(d => d.IdTipoPago)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Pagos_TiposPago");
        });

        modelBuilder.Entity<Role>(entity =>
        {
            entity.HasKey(e => e.IdRol).HasName("PK__Roles__2A49584C67A98088");

            entity.HasIndex(e => e.NombreRol, "UQ__Roles__4F0B537FB8F0F4F0").IsUnique();

            entity.Property(e => e.Activo).HasDefaultValue(true);
            entity.Property(e => e.Descripcion)
                .HasMaxLength(200)
                .IsUnicode(false);
            entity.Property(e => e.NombreRol)
                .HasMaxLength(50)
                .IsUnicode(false);
        });

        modelBuilder.Entity<TiposDocumento>(entity =>
        {
            entity.HasKey(e => e.IdTipoDocumento).HasName("PK__TiposDoc__3AB3332F9346F268");

            entity.ToTable("TiposDocumento");

            entity.HasIndex(e => e.Nombre, "UQ__TiposDoc__75E3EFCF80E83E35").IsUnique();

            entity.Property(e => e.Activo).HasDefaultValue(true);
            entity.Property(e => e.Nombre)
                .HasMaxLength(100)
                .IsUnicode(false);
        });

        modelBuilder.Entity<TiposPago>(entity =>
        {
            entity.HasKey(e => e.IdTipoPago).HasName("PK__TiposPag__EB0AA9E7E26FA413");

            entity.ToTable("TiposPago");

            entity.HasIndex(e => e.Nombre, "UQ__TiposPag__75E3EFCF0AF1FB10").IsUnique();

            entity.Property(e => e.EsUnicoPorExpediente).HasDefaultValue(true);
            entity.Property(e => e.Nombre)
                .HasMaxLength(50)
                .IsUnicode(false);
        });

        modelBuilder.Entity<Usuario>(entity =>
        {
            entity.HasKey(e => e.IdUsuario).HasName("PK__Usuarios__5B65BF974F5F4448");

            entity.HasIndex(e => e.Correo, "UQ__Usuarios__60695A19011A36F2").IsUnique();
            entity.HasIndex(e => e.IdTenant, "IX_Usuarios_IdTenant");

            entity.Property(e => e.Activo).HasDefaultValue(true);
            entity.Property(e => e.Correo)
                .HasMaxLength(100)
                .IsUnicode(false);
            entity.Property(e => e.FechaCreacion)
                .HasDefaultValueSql("CURRENT_TIMESTAMP");
            entity.Property(e => e.Nombre)
                .HasMaxLength(100)
                .IsUnicode(false);
            entity.Property(e => e.PasswordHash)
                .HasMaxLength(255)
                .IsUnicode(false);
            entity.Property(e => e.AccessFailedCount)
                .HasDefaultValue(0);
            entity.Property(e => e.TwoFactorEnabled)
                .HasDefaultValue(false);
            entity.Property(e => e.TwoFactorSecret)
                .HasMaxLength(64)
                .IsUnicode(false);
            entity.Property(e => e.IdTenant).HasDefaultValue(1);

            entity.HasOne(d => d.IdRolNavigation).WithMany(p => p.Usuarios)
                .HasForeignKey(d => d.IdRol)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Usuarios_Roles");

            entity.HasOne(d => d.IdTenantNavigation)
                .WithMany(p => p.Usuarios)
                .HasForeignKey(d => d.IdTenant)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Usuarios_Tenants");
        });

        modelBuilder.Entity<Tenant>(entity =>
        {
            entity.HasKey(e => e.IdTenant).HasName("PK_Tenants");

            entity.ToTable("Tenants");

            entity.HasIndex(e => e.Codigo, "UQ_Tenants_Codigo").IsUnique();

            entity.Property(e => e.Codigo)
                .HasMaxLength(30)
                .IsUnicode(false);
            entity.Property(e => e.Nombre)
                .HasMaxLength(100)
                .IsUnicode(false);
            entity.Property(e => e.Activo).HasDefaultValue(true);
        });

        modelBuilder.Entity<DocumentoPendienteAprobacion>(entity =>
        {
            entity.HasKey(e => e.IdDocumentoPendiente).HasName("PK_DocumentosPendientesAprobacion");

            entity.ToTable("DocumentosPendientesAprobacion");

            entity.HasIndex(e => e.IdExpediente, "IX_DocumentosPendientesAprobacion_IdExpediente");
            entity.HasIndex(e => e.IdUsuarioEnvia, "IX_DocumentosPendientesAprobacion_IdUsuarioEnvia");
            entity.HasIndex(e => e.IdTipoDocumento, "IX_DocumentosPendientesAprobacion_IdTipoDocumento");
            entity.HasIndex(e => e.IdTipoExpediente, "IX_DocumentosPendientesAprobacion_IdTipoExpediente");

            entity.Property(e => e.NumeroExpediente)
                .HasMaxLength(50)
                .IsUnicode(false);

            entity.Property(e => e.ObservacionesUsuario)
                .HasMaxLength(800)
                .IsUnicode(false);

            entity.Property(e => e.ObservacionesInternas)
                .HasMaxLength(800)
                .IsUnicode(false);

            entity.Property(e => e.NombreArchivo)
                .HasMaxLength(150)
                .IsUnicode(false);

            entity.Property(e => e.RutaArchivo)
                .HasMaxLength(255)
                .IsUnicode(false);

            entity.Property(e => e.UrlArchivo)
                .HasMaxLength(255)
                .IsUnicode(false);

            entity.Property(e => e.Estado)
                .HasMaxLength(20)
                .IsUnicode(false)
                .HasDefaultValue("Pendiente");

            entity.Property(e => e.FechaSubida)
                .HasDefaultValueSql("CURRENT_TIMESTAMP");

            entity.HasOne(d => d.Expediente)
                .WithMany()
                .HasForeignKey(d => d.IdExpediente)
                .HasConstraintName("FK_DocumentosPendientesAprobacion_Expedientes");

            entity.HasOne(d => d.UsuarioEnvia)
                .WithMany()
                .HasForeignKey(d => d.IdUsuarioEnvia)
                .HasConstraintName("FK_DocumentosPendientesAprobacion_Usuarios");

            entity.HasOne(d => d.TipoDocumento)
                .WithMany()
                .HasForeignKey(d => d.IdTipoDocumento)
                .HasConstraintName("FK_DocumentosPendientesAprobacion_TiposDocumento");

            entity.HasOne(d => d.TipoExpediente)
                .WithMany(p => p.DocumentosPendientes)
                .HasForeignKey(d => d.IdTipoExpediente)
                .HasConstraintName("FK_DocumentosPendientesAprobacion_TiposExpediente");
        });

        modelBuilder.Entity<DocumentoVersion>(entity =>
        {
            entity.HasKey(e => e.IdDocumentoVersion).HasName("PK_DocumentoVersiones");

            entity.ToTable("DocumentoVersiones");

            entity.HasIndex(e => new { e.IdExpediente, e.IdTipoDocumento, e.Version }, "UQ_DocumentoVersiones_Expediente_Tipo_Version")
                .IsUnique();
            entity.HasIndex(e => e.IdDocumentoPendiente, "IX_DocumentoVersiones_IdDocumentoPendiente");

            entity.Property(e => e.NombreArchivo)
                .HasMaxLength(150)
                .IsUnicode(false);
            entity.Property(e => e.RutaArchivo)
                .HasMaxLength(255)
                .IsUnicode(false);
            entity.Property(e => e.CreadoUtc)
                .HasDefaultValueSql("SYSUTCDATETIME()");

            entity.HasOne(d => d.Expediente)
                .WithMany()
                .HasForeignKey(d => d.IdExpediente)
                .OnDelete(DeleteBehavior.Cascade)
                .HasConstraintName("FK_DocumentoVersiones_Expedientes");

            entity.HasOne(d => d.Usuario)
                .WithMany()
                .HasForeignKey(d => d.IdUsuario)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_DocumentoVersiones_Usuarios");
        });

        modelBuilder.Entity<TipoExpediente>(entity =>
        {
            entity.HasKey(e => e.IdTipoExpediente).HasName("PK_TiposExpediente");

            entity.ToTable("TiposExpediente");

            entity.HasIndex(e => e.Nombre, "UQ_TiposExpediente_Nombre").IsUnique();

            entity.Property(e => e.Activo).HasDefaultValue(true);
            entity.Property(e => e.Nombre)
                .HasMaxLength(100)
                .IsUnicode(false);
        });

        modelBuilder.Entity<EventoCalendario>(entity =>
        {
            entity.HasKey(e => e.IdEvento).HasName("PK_EventosCalendario");

            entity.ToTable("EventosCalendario");

            entity.HasIndex(e => e.IdUsuario, "IX_EventosCalendario_IdUsuario");
            entity.HasIndex(e => e.FechaInicio, "IX_EventosCalendario_FechaInicio");
            entity.HasIndex(e => e.IdExpediente, "IX_EventosCalendario_IdExpediente");

            entity.Property(e => e.Titulo)
                .HasMaxLength(120)
                .IsUnicode(false);
            entity.Property(e => e.Descripcion)
                .HasMaxLength(400)
                .IsUnicode(false);
            entity.Property(e => e.Tipo)
                .HasMaxLength(30)
                .IsUnicode(false)
                .HasDefaultValue("Recordatorio");
            entity.Property(e => e.Color)
                .HasMaxLength(7)
                .IsUnicode(false)
                .HasDefaultValue("#7c3aed");
            entity.Property(e => e.Activo).HasDefaultValue(true);

            entity.HasOne(d => d.Usuario)
                .WithMany()
                .HasForeignKey(d => d.IdUsuario)
                .OnDelete(DeleteBehavior.Cascade)
                .HasConstraintName("FK_EventosCalendario_Usuarios");

            entity.HasOne(d => d.Expediente)
                .WithMany()
                .HasForeignKey(d => d.IdExpediente)
                .HasConstraintName("FK_EventosCalendario_Expedientes");
        });

        modelBuilder.Entity<Notificacion>(entity =>
        {
            entity.HasKey(e => e.IdNotificacion).HasName("PK_Notificaciones");

            entity.ToTable("Notificaciones");

            entity.HasIndex(e => new { e.IdUsuario, e.Leida }, "IX_Notificaciones_Usuario_Leida");
            entity.HasIndex(e => new { e.IdUsuario, e.Tipo, e.ReferenciaId }, "IX_Notificaciones_Usuario_Tipo_Ref");

            entity.Property(e => e.Titulo)
                .HasMaxLength(120)
                .IsUnicode(false);
            entity.Property(e => e.Mensaje)
                .HasMaxLength(400)
                .IsUnicode(false);
            entity.Property(e => e.Enlace)
                .HasMaxLength(255)
                .IsUnicode(false);
            entity.Property(e => e.Tipo)
                .HasMaxLength(30)
                .IsUnicode(false);
            entity.Property(e => e.FechaCreacion)
                .HasDefaultValueSql("CURRENT_TIMESTAMP");

            entity.HasOne(d => d.Usuario)
                .WithMany()
                .HasForeignKey(d => d.IdUsuario)
                .OnDelete(DeleteBehavior.Cascade)
                .HasConstraintName("FK_Notificaciones_Usuarios");
        });

        modelBuilder.Entity<PasswordResetToken>(entity =>
        {
            entity.HasKey(e => e.IdPasswordResetToken).HasName("PK_PasswordResetTokens");

            entity.ToTable("PasswordResetTokens");

            entity.HasIndex(e => e.TokenHash, "UQ_PasswordResetTokens_TokenHash").IsUnique();
            entity.HasIndex(e => new { e.IdUsuario, e.UsadoUtc }, "IX_PasswordResetTokens_Usuario_Usado");

            entity.Property(e => e.TokenHash)
                .HasMaxLength(64)
                .IsUnicode(false);
            entity.Property(e => e.IpSolicitud)
                .HasMaxLength(45)
                .IsUnicode(false);
            entity.Property(e => e.CreadoUtc)
                .HasDefaultValueSql("SYSUTCDATETIME()");

            entity.HasOne(d => d.Usuario)
                .WithMany()
                .HasForeignKey(d => d.IdUsuario)
                .OnDelete(DeleteBehavior.Cascade)
                .HasConstraintName("FK_PasswordResetTokens_Usuarios");
        });

        modelBuilder.Entity<UserSession>(entity =>
        {
            entity.HasKey(e => e.IdUserSession).HasName("PK_UserSessions");

            entity.ToTable("UserSessions");

            entity.HasIndex(e => e.SessionId, "UQ_UserSessions_SessionId").IsUnique();
            entity.HasIndex(e => new { e.IdUsuario, e.RevocadoUtc }, "IX_UserSessions_Usuario_Revocado");

            entity.Property(e => e.IpAddress)
                .HasMaxLength(45)
                .IsUnicode(false);
            entity.Property(e => e.UserAgent)
                .HasMaxLength(256);
            entity.Property(e => e.CreadoUtc)
                .HasDefaultValueSql("SYSUTCDATETIME()");

            entity.HasOne(d => d.Usuario)
                .WithMany()
                .HasForeignKey(d => d.IdUsuario)
                .OnDelete(DeleteBehavior.Cascade)
                .HasConstraintName("FK_UserSessions_Usuarios");
        });

        modelBuilder.Entity<AuditoriaGlobal>(entity =>
        {
            entity.HasKey(e => e.IdAuditoria).HasName("PK_AuditoriaGlobal");

            entity.ToTable("AuditoriaGlobal");

            entity.HasIndex(e => e.Fecha, "IX_AuditoriaGlobal_Fecha");
            entity.HasIndex(e => e.Modulo, "IX_AuditoriaGlobal_Modulo");

            entity.Property(e => e.Modulo)
                .HasMaxLength(50)
                .IsUnicode(false);
            entity.Property(e => e.Accion)
                .HasMaxLength(200)
                .IsUnicode(false);
            entity.Property(e => e.Detalle)
                .HasMaxLength(500)
                .IsUnicode(false);
            entity.Property(e => e.IpAddress)
                .HasMaxLength(45)
                .IsUnicode(false);
            entity.Property(e => e.Fecha)
                .HasDefaultValueSql("CURRENT_TIMESTAMP");

            entity.HasOne(d => d.IdUsuarioNavigation)
                .WithMany()
                .HasForeignKey(d => d.IdUsuario)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName("FK_AuditoriaGlobal_Usuarios");

            entity.HasOne(d => d.IdExpedienteNavigation)
                .WithMany()
                .HasForeignKey(d => d.IdExpediente)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName("FK_AuditoriaGlobal_Expedientes");
        });

        modelBuilder.Entity<RecordatorioEmail>(entity =>
        {
            entity.HasKey(e => e.IdRecordatorio).HasName("PK_RecordatoriosEmail");
            entity.ToTable("RecordatoriosEmail");
            entity.HasIndex(e => e.Clave, "UQ_RecordatoriosEmail_Clave").IsUnique();
            entity.Property(e => e.Clave)
                .HasMaxLength(120)
                .IsUnicode(false);
        });

        OnModelCreatingPartial(modelBuilder);
    }

    partial void OnModelCreatingPartial(ModelBuilder modelBuilder);
}
