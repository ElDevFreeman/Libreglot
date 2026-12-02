namespace Libreglot.Web.Components.Account;

/// <summary>Spanish messages for the error codes AccountEndpoints sends back (ours and ASP.NET Identity's).</summary>
internal static class AccountErrors
{
    public static string? Describe(string? code) => code switch
    {
        null or "" => null,
        "credentials" => "Correo o contraseña incorrectos.",
        "locked" => "Demasiados intentos fallidos. Espera unos minutos e inténtalo de nuevo.",
        "mismatch" => "Las contraseñas no coinciden.",
        "external" => "No se pudo iniciar sesión con Google. Inténtalo de nuevo.",
        "external-email" => "Google no compartió tu correo, así que no podemos crear la cuenta.",
        "DuplicateEmail" or "DuplicateUserName" => "Ya existe una cuenta con ese correo. Inicia sesión.",
        "InvalidEmail" or "InvalidUserName" => "Ese correo no es válido.",
        "PasswordTooShort" => "La contraseña debe tener al menos 8 caracteres.",
        "PasswordRequiresDigit" => "La contraseña debe tener al menos un número.",
        "PasswordRequiresLower" => "La contraseña debe tener al menos una minúscula.",
        "PasswordRequiresUniqueChars" => "Usa una contraseña con más caracteres distintos.",
        _ => "Algo salió mal. Inténtalo de nuevo."
    };
}
