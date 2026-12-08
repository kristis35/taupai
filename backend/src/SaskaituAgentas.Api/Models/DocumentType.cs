namespace SaskaituAgentas.Api.Models;

/// <summary>Įkelto dokumento rūšis.</summary>
public enum DocumentType
{
    /// <summary>Sąskaita (pvz. mėnesio elektros sąskaita) – iš jos nustatomas suvartojimas ir kaina.</summary>
    Bill,

    /// <summary>Pasirašyta sutartis ar jos priedas – iš jos nustatomos sąlygos ir pabaigos data.</summary>
    Contract,

    Other,
}
