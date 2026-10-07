namespace CleanArchitecture.Domain.Entities.LineOperators;

public sealed class LineOperator
{
    private LineOperator(Guid id, string code, string name) { Id = id; Code = code; Name = name; IsActive = true; }
    private LineOperator() { Code = null!; Name = null!; } // EF Core
    public Guid Id { get; private set; }
    public string Code { get; private set; }
    public string Name { get; private set; }
    public bool IsActive { get; private set; }
    public static LineOperator Create(string code, string name)
    {
        if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(name)) throw new DomainException(ErrorCodes.InvalidValue, "Line operator code and name are required.");
        return new LineOperator(Guid.NewGuid(), code.Trim().ToUpperInvariant(), name.Trim());
    }
    public void Rename(string name) { if (string.IsNullOrWhiteSpace(name)) throw new DomainException(ErrorCodes.InvalidValue, "Line operator name is required."); Name = name.Trim(); }
    public void Deactivate() => IsActive = false;
    public void Activate() => IsActive = true;
}
