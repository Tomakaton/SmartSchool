namespace SmartSchool.API.Models.Enums;

/// <summary>
/// Outcome of provisioning a user into an institution: either a brand-new account awaiting
/// activation (<c>PENDING_ACTIVATION</c>) or an existing global user attached (<c>LINKED</c>).
/// </summary>
public enum UserProvisioningStatus
{
    PendingActivation,
    Linked
}
