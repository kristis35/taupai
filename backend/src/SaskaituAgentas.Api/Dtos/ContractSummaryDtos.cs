using SaskaituAgentas.Api.Models;

namespace SaskaituAgentas.Api.Dtos;

/// <summary>Namų ūkio mėnesinių išlaidų suvestinė (vartotojo Dashboard).</summary>
public record ExpenseSummaryResponse(
    int ContractCount,
    /// <summary>Šiandien mokama suma per mėnesį (pagal <see cref="ContractResponse.CurrentMonthlyCost"/>).</summary>
    decimal MonthlyTotal,
    /// <summary>Mėnesio suma, kai baigsis visos žinomos nuolaidos.</summary>
    decimal MonthlyTotalAfterDiscounts,
    /// <summary>Prognozuojamos išlaidos per artimiausius 12 mėnesių (<see cref="Months"/> suma).</summary>
    decimal NextYearTotal,
    int ExpiringSoonCount,
    int ExpiredCount,
    IReadOnlyList<CategoryExpense> ByCategory,
    /// <summary>12 mėnesių prognozė, pradedant einamuoju mėnesiu.</summary>
    IReadOnlyList<MonthExpense> Months,
    /// <summary>Per artimiausius 12 mėnesių besibaigiančios nuolaidos, artimiausios pirmos.</summary>
    IReadOnlyList<UpcomingPriceChange> UpcomingPriceChanges);

public record CategoryExpense(ContractCategory Category, int ContractCount, decimal MonthlyTotal);

/// <param name="Month">Pirmoji mėnesio diena.</param>
public record MonthExpense(DateOnly Month, decimal Total);

/// <param name="NewMonthlyCost">Kaina pasibaigus nuolaidai; null – nenurodyta.</param>
public record UpcomingPriceChange(
    Guid ContractId,
    ContractCategory Category,
    string ProviderName,
    DateOnly DiscountEndDate,
    int DaysUntilDiscountEnd,
    decimal CurrentMonthlyCost,
    decimal? NewMonthlyCost);
