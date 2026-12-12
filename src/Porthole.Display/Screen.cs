namespace Porthole.Display;

/// <summary>
/// The area the Display has to draw in, in CSS pixels, as the device's browser last reported it. The Admin's preview
/// draws at this size, so it wraps text and spaces widgets as the device does.
/// </summary>
public sealed class Screen {
	/// <summary>
	/// Raised when a Display reports a different size.
	/// </summary>
	public event Action? Changed;

	/// <summary>
	/// The width in CSS pixels; 1280 until a Display reports.
	/// </summary>
	public Int32 Width { get; private set; } = 1280;

	/// <summary>
	/// The height in CSS pixels; 800 until a Display reports.
	/// </summary>
	public Int32 Height { get; private set; } = 800;

	/// <summary>
	/// Takes the size a Display measured.
	/// </summary>
	/// <param name="width">
	/// Its width in CSS pixels.
	/// </param>
	/// <param name="height">
	/// Its height in CSS pixels.
	/// </param>
	/// <exception cref="ArgumentOutOfRangeException">
	/// Either side is not positive.
	/// </exception>
	public void Measure(Int32 width, Int32 height) {
		ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
		ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);

		if (width == this.Width && height == this.Height) {
			return;
		}
		this.Width = width;
		this.Height = height;
		this.Changed?.Invoke();
	}
}
