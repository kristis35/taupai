using System.ComponentModel.DataAnnotations;

namespace SaskaituAgentas.Api.Configuration;

/// <summary>Bendri programos nustatymai.</summary>
public class AppSettings
{
    public const string Section = "App";

    /// <summary>Viešas frontend'o adresas: iš jo sudaromos nuorodos laiškuose (kvietimai, sąskaitos, ataskaitos) ir grįžimo po mokėjimo adresai.</summary>
    [Required, Url] public string PublicUrl { get; set; } = "http://localhost:3000";

    /// <summary>Viešas API adresas (mokėjimų tiekėjo pranešimams, pvz. Paysera callback). Tuščias – kaip <see cref="PublicUrl"/>.</summary>
    [Url] public string? ApiPublicUrl { get; set; }

    public string Link(string path) => PublicUrl.TrimEnd('/') + "/" + path.TrimStart('/');

    public string ApiLink(string path) => (string.IsNullOrWhiteSpace(ApiPublicUrl) ? PublicUrl : ApiPublicUrl).TrimEnd('/') + "/" + path.TrimStart('/');
}
