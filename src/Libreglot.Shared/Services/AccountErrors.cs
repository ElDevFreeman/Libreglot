namespace Libreglot.Shared.Services;

/// <summary>Spanish messages for the error codes of the API's account endpoints (ours and ASP.NET Identity's).</summary>
public static class AccountErrors
{
    public static string? Describe(string? code) => code switch
    {
        null or "" => null,
        "credentials" => "Correo o contraseña incorrectos.",
        "locked" => "Demasiados intentos fallidos. Espera unos minutos e inténtalo de nuevo.",
        "mismatch" => "Las contraseñas no coinciden.",
        "external" => "No se pudo iniciar sesión con Google. Inténtalo de nuevo.",
        "busy" => "Demasiados intentos seguidos. Espera un minuto e inténtalo de nuevo.",
        "offline" => "No hay conexión con el servidor. Revisa tu conexión a internet.",
        "signedout" => "Tu sesión caducó. Inicia sesión otra vez para borrar la cuenta.",
        "DuplicateEmail" or "DuplicateUserName" => "Ya existe una cuenta con ese correo. Inicia sesión.",
        "InvalidEmail" or "InvalidUserName" => "Ese correo no es válido.",
        "PasswordTooShort" => "La contraseña debe tener al menos 8 caracteres.",
        "PasswordRequiresDigit" => "La contraseña debe tener al menos un número.",
        "PasswordRequiresLower" => "La contraseña debe tener al menos una minúscula.",
        "PasswordRequiresUniqueChars" => "Usa una contraseña con más caracteres distintos.",
        _ => "Algo salió mal. Inténtalo de nuevo."
    };
}
