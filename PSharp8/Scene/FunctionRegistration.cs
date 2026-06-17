namespace PSharp8.Scene;

internal class FunctionRegistration : IFunctionHandle
{
    public PauseBehavior PauseBehavior { get; set; }
    public bool Enabled { get; set; } = true;
    public bool ReceivesInput { get; set; }
    public required Action Callback { get; init; }
}
