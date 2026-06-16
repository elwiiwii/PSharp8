namespace PSharp8.Input;

public struct PicoMouseState
{
	#region Public Properties
    
	public (float X, float Y) ScenePosition
	{
		get;
		internal set;
	}
    
	public InputState LeftButton
	{
		get;
		internal set;
	}
	
	public InputState MiddleButton
	{
		get;
		internal set;
	}
	
	public InputState RightButton
	{
		get;
		internal set;
	}
	
	public InputState XButton1
	{
		get;
		internal set;
	}
	
	public InputState XButton2
	{
		get;
		internal set;
	}
	
	public int ScrollWheelValue
	{
		get;
		internal set;
	}
	
    #endregion
    #region Public Constructor

    public PicoMouseState (
		float x,
		float y,
		int scrollWheel,
		InputState leftButton,
		InputState middleButton,
		InputState rightButton,
		InputState xButton1,
		InputState xButton2)
    {
		ScenePosition = (x, y);
		ScrollWheelValue = scrollWheel;
		LeftButton = leftButton;
		MiddleButton = middleButton;
		RightButton = rightButton;
		XButton1 = xButton1;
		XButton2 = xButton2;
	}
    
	#endregion
	#region Public Static Operators and Override Methods
    
	public static bool operator ==(PicoMouseState left, PicoMouseState right)
	{
		return	left.ScenePosition.X == right.ScenePosition.X &&
				left.ScenePosition.Y == right.ScenePosition.Y &&
				left.LeftButton == right.LeftButton &&
				left.MiddleButton == right.MiddleButton &&
				left.RightButton == right.RightButton &&
				left.ScrollWheelValue == right.ScrollWheelValue &&
				left.XButton1 == right.XButton1 &&
				left.XButton2 == right.XButton2;
	}
	
	public static bool operator !=(PicoMouseState left, PicoMouseState right)
	{
		return !(left == right);
	}
    
	public override bool Equals(object? obj)
	{
		return (obj is PicoMouseState state) && (this == state);
	}
	
	public override int GetHashCode()
	{
		return HashCode.Combine(
			ScenePosition.X, ScenePosition.Y,
			LeftButton, MiddleButton, RightButton,
			XButton1, XButton2,
			ScrollWheelValue);
	}
    
	#endregion
}
