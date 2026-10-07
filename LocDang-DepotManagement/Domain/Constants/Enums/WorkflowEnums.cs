namespace CleanArchitecture.Domain.Constants.Enums;

public enum UserRole { Admin, Operator, Viewer }
public enum AuditAction
{
    Login,
    LoginFailed,
    Create,
    Update,
    Delete,
    GateIn,
    GateOut,
    Move,
    Relocate,
    ReportDamage,
    Reclassify
}
public enum DeliveryOrderStatus { Draft, Active, Cancelled, Closed }
public enum MovementStatus { Pending, Completed, Cancelled, Expired }
