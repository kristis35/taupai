namespace SaskaituAgentas.Api.Storage;

/// <summary>
/// Privati failų saugykla. Raktus generuoja serveris (ne vartotojas), todėl jie negali nurodyti kelio už saugyklos ribų.
/// Prieigos teises tikrina kviečiantis kodas – saugykla jų nežino.
/// </summary>
public interface IDocumentStorage
{
    Task SaveAsync(string key, Stream content, CancellationToken ct = default);

    /// <summary>Atidaro failą skaitymui arba grąžina null, jei jo nėra.</summary>
    Task<Stream?> OpenReadAsync(string key, CancellationToken ct = default);

    Task DeleteAsync(string key, CancellationToken ct = default);

    /// <summary>Ištrina visus failus, kurių raktas prasideda <paramref name="prefix"/> (pvz. viso namų ūkio).</summary>
    Task DeletePrefixAsync(string prefix, CancellationToken ct = default);
}
