using Microsoft.Extensions.DependencyInjection;

namespace OfekTutor;

public partial class App : Application
{
	public App()
	{
		InitializeComponent();
		// העיצוב הוא במצב בהיר בלבד (גם כשהטלפון / Windows במצב כהה)
		UserAppTheme = AppTheme.Light;
	}

	protected override Window CreateWindow(IActivationState? activationState)
	{
		return new Window(new AppShell());
	}
}