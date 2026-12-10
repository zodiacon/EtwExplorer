using MahApps.Metro;
using Prism.Commands;
using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using EtwExplorer.Properties;

namespace EtwExplorer {
	/// <summary>
	/// Switches the application between the light and dark MahApps base themes and
	/// remembers the choice in user settings. State is static because the theme is
	/// application-wide while every open main window has its own view model.
	/// </summary>
	static class AppTheme {
		const string LightTheme = "BaseLight";
		const string DarkTheme = "BaseDark";

		public static event EventHandler<PropertyChangedEventArgs> StaticPropertyChanged;

		static bool _isDark;
		public static bool IsDark => _isDark;
		public static bool IsLight => !_isDark;

		public static ICommand SetLightCommand { get; } = new DelegateCommand(() => Apply(false, save: true));
		public static ICommand SetDarkCommand { get; } = new DelegateCommand(() => Apply(true, save: true));

		/// <summary>Applies the theme saved in user settings. Call once at startup.</summary>
		public static void ApplySaved() {
			Apply(string.Equals(Settings.Default.Theme, DarkTheme, StringComparison.OrdinalIgnoreCase), save: false);
		}

		static void Apply(bool dark, bool save) {
			var app = Application.Current;
			var current = ThemeManager.DetectAppStyle(app);
			ThemeManager.ChangeAppStyle(app, current.Item2, ThemeManager.GetAppTheme(dark ? DarkTheme : LightTheme));

			_isDark = dark;
			StaticPropertyChanged?.Invoke(null, new PropertyChangedEventArgs(nameof(IsDark)));
			StaticPropertyChanged?.Invoke(null, new PropertyChangedEventArgs(nameof(IsLight)));

			if (save) {
				Settings.Default.Theme = dark ? DarkTheme : LightTheme;
				Settings.Default.Save();
			}
		}
	}
}
