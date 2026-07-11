    using System;
    using System.Collections.Generic;

    namespace BreakSystem.Web.Models;

    public partial class Usuario
    {
        public int IdUsuario { get; set; }

        public string Nombre { get; set; } = null!;

        public string Correo { get; set; } = null!;

        public string PasswordHash { get; set; } = null!;

        public int IdRol { get; set; }

        /// <summary>Despacho / inquilino al que pertenece el usuario.</summary>
        public int IdTenant { get; set; } = 1;

        public bool Activo { get; set; }

        public DateTime FechaCreacion { get; set; }

        /// <summary>Intentos fallidos consecutivos. Se reinicia tras un login correcto.</summary>
        public int AccessFailedCount { get; set; }

        /// <summary>Instante (UTC) hasta el que la cuenta queda bloqueada; null = sin bloqueo.</summary>
        public DateTime? LockoutEndUtc { get; set; }

        /// <summary>Indica si el usuario tiene activada la verificación en dos pasos (TOTP).</summary>
        public bool TwoFactorEnabled { get; set; }

        /// <summary>Secreto TOTP en Base32. Null mientras 2FA no está confirmado.</summary>
        public string? TwoFactorSecret { get; set; }

        public virtual ICollection<Expediente> Expedientes { get; set; } = new List<Expediente>();

        public virtual ICollection<Historiale> Historiales { get; set; } = new List<Historiale>();

        public virtual Role IdRolNavigation { get; set; } = null!;

        public virtual Tenant IdTenantNavigation { get; set; } = null!;
    }
