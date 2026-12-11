using System.Security.Cryptography;
using SolicitudImportaciones.Application.Interfaces;
using SolicitudImportaciones.Domain.Entities;
using SolicitudImportaciones.Domain.Enums;

namespace SolicitudImportaciones.Application.Services;

/// <summary>Perfiles de rol corporativos precargados para control RBAC.</summary>
public static class DefaultRoleProfiles
{
    /// <summary>Retorna los 4 perfiles base del sistema.</summary>
    public static IReadOnlyList<PerfilRol> GetSeededProfiles() =>
    [
        new PerfilRol
        {
            Id = 1,
            Nombre = "Administrador",
            Descripcion = "Control total de importaciones, cotizaciones, bodega, migración Access, seguridad y configuración.",
            EsSistema = true,
            Permisos = Enum.GetValues<PermisoSistema>()
        },
        new PerfilRol
        {
            Id = 2,
            Nombre = "Planificador Compras",
            Descripcion = "Gestión completa de repuestos, cotizaciones, catálogos y solicitudes de importación PE/TE.",
            EsSistema = false,
            Permisos =
            [
                PermisoSistema.VerDashboard,
                PermisoSistema.ConsultarInformacion,
                PermisoSistema.EditarMaestroItems,
                PermisoSistema.GestionarCotizaciones,
                PermisoSistema.CrearPedidos,
                PermisoSistema.ModificarPedidos,
                PermisoSistema.AnularEliminarPedidos,
                PermisoSistema.AdministrarCatalogos
            ]
        },
        new PerfilRol
        {
            Id = 3,
            Nombre = "Bodega / Recepción",
            Descripcion = "Consulta de pedidos y registro de recepciones parciales/totales e ingreso N° Pedido SAP.",
            EsSistema = false,
            Permisos =
            [
                PermisoSistema.VerDashboard,
                PermisoSistema.ConsultarInformacion,
                PermisoSistema.GestionarRecepciones
            ]
        },
        new PerfilRol
        {
            Id = 4,
            Nombre = "Consulta / Visor",
            Descripcion = "Acceso de solo lectura a tablero, solicitudes, cotizaciones y catálogos sin permisos de escritura.",
            EsSistema = false,
            Permisos =
            [
                PermisoSistema.VerDashboard,
                PermisoSistema.ConsultarInformacion
            ]
        }
    ];
}

/// <summary>Utilidades criptográficas PBKDF2-HMAC-SHA256 y validación de complejidad de contraseñas.</summary>
public static class PasswordSecurity
{
    private const int SaltSize = 16;
    private const int HashSize = 32;
    private const int Iterations = 100_000;

    /// <summary>Genera hash y salt aleatorio PBKDF2-SHA256 para almacenar credenciales de forma segura.</summary>
    public static (string HashBase64, string SaltBase64) HashPassword(string password)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(password);
        (bool valid, string message) = ValidateComplexity(password);
        if (!valid)
        {
            throw new ArgumentException(message, nameof(password));
        }

        byte[] salt = RandomNumberGenerator.GetBytes(SaltSize);
        byte[] hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, HashSize);
        return (Convert.ToBase64String(hash), Convert.ToBase64String(salt));
    }

    /// <summary>Verifica una contraseña en tiempo constante.</summary>
    public static bool VerifyPassword(string password, string expectedHashBase64, string saltBase64)
    {
        if (string.IsNullOrWhiteSpace(password) ||
            password.Length > 256 ||
            string.IsNullOrWhiteSpace(expectedHashBase64) ||
            string.IsNullOrWhiteSpace(saltBase64))
        {
            return false;
        }

        try
        {
            byte[] salt = Convert.FromBase64String(saltBase64);
            byte[] expected = Convert.FromBase64String(expectedHashBase64);
            if (salt.Length != SaltSize || expected.Length != HashSize)
            {
                return false;
            }

            byte[] actual = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, expected.Length);
            return CryptographicOperations.FixedTimeEquals(actual, expected);
        }
        catch (FormatException)
        {
            return false;
        }
    }

    /// <summary>Valida longitud mínima (8 caracteres) y presencia de letras y números.</summary>
    public static (bool Valid, string Message) ValidateComplexity(string password)
    {
        if (string.IsNullOrWhiteSpace(password) || password.Length < 8)
        {
            return (false, "La contraseña debe tener al menos 8 caracteres.");
        }

        if (password.Length > 256)
        {
            return (false, "La contraseña no puede superar 256 caracteres.");
        }

        bool hasLetter = password.Any(char.IsLetter);
        bool hasDigit = password.Any(char.IsDigit);
        if (!hasLetter || !hasDigit)
        {
            return (false, "La contraseña debe combinar letras y al menos un dígito.");
        }

        return (true, string.Empty);
    }
}

/// <summary>Resultado de intento de inicio de sesión.</summary>
public sealed record LoginResult(bool Success, string Message, Usuario? Usuario = null, bool RequiresPasswordChange = false);

/// <summary>Servicio de sesión autenticada, bloqueo ante fuerza bruta y control RBAC.</summary>
public sealed class AuthSessionService(IAuthRepository authRepository)
{
    private const int MaxFailedAttempts = 5;
    private static readonly TimeSpan LockoutDuration = TimeSpan.FromSeconds(30);
    private readonly IAuthRepository _authRepository = authRepository;
    private readonly HashSet<PermisoSistema> _activePermissions = [];

    /// <summary>Usuario actualmente autenticado, o null si no hay sesión.</summary>
    public Usuario? CurrentUser { get; private set; }

    /// <summary>Nombre de usuario actual para auditoría.</summary>
    public string CurrentUsername => CurrentUser?.NombreUsuario ?? "sistema";

    /// <summary>Autentica un usuario verificando estado activo, bloqueo temporal y hash PBKDF2.</summary>
    public async Task<LoginResult> LoginAsync(string? username, string? plainPassword, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrEmpty(plainPassword))
        {
            return new LoginResult(false, "Debe ingresar usuario y contraseña.");
        }

        string normalized = username.Trim();
        Usuario? user = await _authRepository.GetUsuarioByUsernameAsync(normalized, ct).ConfigureAwait(false);
        if (user is null)
        {
            await _authRepository.AddAuditAsync(normalized, "LOGIN_FALLIDO", "Seguridad", normalized, "Usuario no registrado.", ct).ConfigureAwait(false);
            return new LoginResult(false, "Usuario o contraseña incorrectos.");
        }

        if (!user.Activo)
        {
            await _authRepository.AddAuditAsync(user.NombreUsuario, "LOGIN_DENEGADO", "Seguridad", user.NombreUsuario, "Cuenta inactiva.", ct).ConfigureAwait(false);
            return new LoginResult(false, "La cuenta se encuentra inactiva. Contacte al administrador.");
        }

        if (user.BloqueadoHastaUtc.HasValue && user.BloqueadoHastaUtc.Value > DateTime.UtcNow)
        {
            int secs = (int)Math.Ceiling((user.BloqueadoHastaUtc.Value - DateTime.UtcNow).TotalSeconds);
            return new LoginResult(false, $"Cuenta bloqueada temporalmente por intentos fallidos. Reintente en {secs} s.");
        }

        if (!PasswordSecurity.VerifyPassword(plainPassword, user.PasswordHash, user.PasswordSalt))
        {
            int nextAttempts = user.IntentosFallidos + 1;
            DateTime? lockedUntil = nextAttempts >= MaxFailedAttempts ? DateTime.UtcNow.Add(LockoutDuration) : null;
            await _authRepository.RegisterLoginFailureAsync(user.Id, nextAttempts, lockedUntil, ct).ConfigureAwait(false);
            await _authRepository.AddAuditAsync(user.NombreUsuario, "LOGIN_FALLIDO", "Seguridad", user.NombreUsuario, $"Intento fallido #{nextAttempts}.", ct).ConfigureAwait(false);
            return lockedUntil.HasValue
                ? new LoginResult(false, "Demasiados intentos fallidos. Cuenta bloqueada durante 30 segundos.")
                : new LoginResult(false, "Usuario o contraseña incorrectos.");
        }

        await _authRepository.RegisterLoginSuccessAsync(user.Id, ct).ConfigureAwait(false);

        CurrentUser = user;
        _activePermissions.Clear();
        foreach (PermisoSistema p in user.Permisos)
        {
            // Defensa en profundidad: solo perfil Administrador (Id=1) conserva AdministrarSeguridad / ConfigurarSistema si no es admin explícito
            if (p is PermisoSistema.AdministrarSeguridad or PermisoSistema.ConfigurarSistema &&
                !string.Equals(user.NombrePerfil, "Administrador", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            _activePermissions.Add(p);
        }

        await _authRepository.AddAuditAsync(user.NombreUsuario, "LOGIN_OK", "Seguridad", user.NombreUsuario, $"Inicio de sesión ({user.NombrePerfil}).", ct).ConfigureAwait(false);
        return new LoginResult(true, "Sesión iniciada correctamente.", user, user.DebeCambiarClave);
    }

    /// <summary>Cambia la contraseña del usuario actualmente autenticado.</summary>
    public async Task ChangeOwnPasswordAsync(string currentPassword, string newPassword, string confirmPassword, CancellationToken ct = default)
    {
        if (CurrentUser is null)
        {
            throw new UnauthorizedAccessException("No hay una sesión autenticada activa.");
        }

        if (!PasswordSecurity.VerifyPassword(currentPassword, CurrentUser.PasswordHash, CurrentUser.PasswordSalt))
        {
            throw new UnauthorizedAccessException("La contraseña actual es incorrecta.");
        }

        if (!string.Equals(newPassword, confirmPassword, StringComparison.Ordinal))
        {
            throw new ArgumentException("La confirmación no coincide con la nueva contraseña.");
        }

        (bool valid, string msg) = PasswordSecurity.ValidateComplexity(newPassword);
        if (!valid)
        {
            throw new ArgumentException(msg);
        }

        if (CurrentUser.DebeCambiarClave && string.Equals(currentPassword, newPassword, StringComparison.Ordinal))
        {
            throw new ArgumentException("Debe definir una contraseña distinta a la contraseña inicial.");
        }

        (string hash, string salt) = PasswordSecurity.HashPassword(newPassword);
        await _authRepository.UpdatePasswordAsync(CurrentUser.Id, hash, salt, debeCambiarClave: false, CurrentUser.NombreUsuario, ct).ConfigureAwait(false);
        CurrentUser.PasswordHash = hash;
        CurrentUser.PasswordSalt = salt;
        CurrentUser.DebeCambiarClave = false;
    }

    /// <summary>Cierra la sesión actual limpiando los permisos en memoria.</summary>
    public void Logout()
    {
        CurrentUser = null;
        _activePermissions.Clear();
    }

    /// <summary>Indica si el usuario activo dispone del permiso solicitado.</summary>
    public bool HasPermission(PermisoSistema permission)
    {
        return CurrentUser is not null && _activePermissions.Contains(permission);
    }

    /// <summary>Lanza <see cref="UnauthorizedAccessException"/> si falta el permiso requerido.</summary>
    public void DemandPermission(PermisoSistema permission)
    {
        if (!HasPermission(permission))
        {
            throw new UnauthorizedAccessException($"El perfil actual no tiene permiso para '{permission}'.");
        }
    }
}
