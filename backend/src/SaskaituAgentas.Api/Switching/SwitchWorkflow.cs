using SaskaituAgentas.Api.Models;

namespace SaskaituAgentas.Api.Switching;

/// <summary>Keitimo užklausos būsenų perėjimai (SW-05).</summary>
public static class SwitchWorkflow
{
    private static readonly Dictionary<SwitchRequestStatus, SwitchRequestStatus[]> AdminTransitions = new()
    {
        [SwitchRequestStatus.New] = [SwitchRequestStatus.Reviewing, SwitchRequestStatus.AwaitingCustomer, SwitchRequestStatus.Cancelled],
        [SwitchRequestStatus.Reviewing] = [SwitchRequestStatus.AwaitingCustomer, SwitchRequestStatus.InProgress, SwitchRequestStatus.Cancelled],
        [SwitchRequestStatus.AwaitingCustomer] = [SwitchRequestStatus.Reviewing, SwitchRequestStatus.InProgress, SwitchRequestStatus.Cancelled],
        [SwitchRequestStatus.InProgress] = [SwitchRequestStatus.AwaitingCustomer, SwitchRequestStatus.Completed, SwitchRequestStatus.Cancelled],
        [SwitchRequestStatus.Completed] = [],
        [SwitchRequestStatus.Cancelled] = [],
    };

    /// <summary>Kurios būsenos laikomos atviromis – sutarčiai vienu metu gali būti tik viena atvira užklausa.</summary>
    public static bool IsOpen(SwitchRequestStatus status) =>
        status is not (SwitchRequestStatus.Completed or SwitchRequestStatus.Cancelled);

    /// <summary>Į kokias būsenas vadybininkas gali perkelti užklausą.</summary>
    public static IReadOnlyList<SwitchRequestStatus> NextForAdmin(SwitchRequestStatus status) => AdminTransitions[status];

    public static bool AdminCanMove(SwitchRequestStatus from, SwitchRequestStatus to) => AdminTransitions[from].Contains(to);

    /// <summary>Klientas gali atšaukti, kol keitimas dar nepradėtas vykdyti pas teikėjus.</summary>
    public static bool CustomerCanCancel(SwitchRequestStatus status) =>
        status is SwitchRequestStatus.New or SwitchRequestStatus.Reviewing or SwitchRequestStatus.AwaitingCustomer;

    /// <summary>Klientas atsako tik į vadybininko klausimą; atsakius užklausa grįžta peržiūrai.</summary>
    public static bool CustomerCanReply(SwitchRequestStatus status) => status == SwitchRequestStatus.AwaitingCustomer;

    /// <summary>Būsenos, kurioms vadybininkas privalo parašyti komentarą klientui.</summary>
    public static bool NoteRequired(SwitchRequestStatus to) =>
        to is SwitchRequestStatus.AwaitingCustomer or SwitchRequestStatus.Cancelled;
}
