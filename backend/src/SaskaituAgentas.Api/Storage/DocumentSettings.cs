using System.ComponentModel.DataAnnotations;

namespace SaskaituAgentas.Api.Storage;

public class DocumentSettings
{
    public const string Section = "Documents";

    /// <summary>
    /// Privačios saugyklos katalogas. Santykinis kelias skaičiuojamas nuo API turinio šaknies. Katalogas niekada
    /// neatiduodamas kaip statiniai failai – failus galima gauti tik per autorizuotus API maršrutus.
    /// </summary>
    [Required] public string StoragePath { get; set; } = "storage/documents";

    /// <summary>Didžiausias įkeliamo failo dydis baitais (numatytai 10 MB).</summary>
    [Range(1, 100 * 1024 * 1024)] public long MaxFileSizeBytes { get; set; } = 10 * 1024 * 1024;

    /// <summary>Šifruoti failus saugykloje (<see cref="EncryptedDocumentStorage"/>). Numatytai įjungta.</summary>
    public bool EncryptAtRest { get; set; } = true;
}
