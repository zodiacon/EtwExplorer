using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;

namespace EtwExplorer.Behaviors {
	static class ClipboardHelper {
		// The clipboard is a shared resource; another process (clipboard managers, RDP) can briefly hold it open,
		// which surfaces as CLIPBRD_E_CANT_OPEN. Retry a few times before reporting failure.
		public static bool TrySetText(string text, out string error) {
			error = null;
			if (text == null)
				text = string.Empty;

			for (int attempt = 0; ; attempt++) {
				try {
					Clipboard.SetDataObject(text, true);
					return true;
				}
				catch (ExternalException ex) {
					if (attempt >= 4) {
						error = ex.Message;
						return false;
					}
					Thread.Sleep(50);
				}
			}
		}
	}
}
