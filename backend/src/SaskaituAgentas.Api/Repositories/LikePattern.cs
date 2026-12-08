namespace SaskaituAgentas.Api.Repositories;

internal static class LikePattern
{
    /// <summary>(I)LIKE šablonas „turi tekstą“: vartotojo įvestyje %, _ ir \ ekranuojami.</summary>
    public static string Contains(string value) => $"%{Escape(value.Trim())}%";

    private static string Escape(string value) =>
        value.Replace(@"\", @"\\").Replace("%", @"\%").Replace("_", @"\_");
}
