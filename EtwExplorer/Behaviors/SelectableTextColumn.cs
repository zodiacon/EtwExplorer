using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;

namespace EtwExplorer.Behaviors {
	/// <summary>
	/// A DataGridTextColumn whose cells are borderless read-only TextBoxes instead of TextBlocks,
	/// so cell text can be highlighted with the mouse (drag / double-click) and copied with Ctrl+C.
	/// Use it in place of DataGridTextColumn; Binding (incl. StringFormat), FontWeight and an ElementStyle
	/// TextAlignment setter are honoured.
	/// </summary>
	class SelectableTextColumn : DataGridTextColumn {
		protected override FrameworkElement GenerateElement(DataGridCell cell, object dataItem) {
			var box = new TextBox {
				IsReadOnly = true,
				BorderThickness = new Thickness(0),
				Background = Brushes.Transparent,
				Padding = new Thickness(0),
				MinHeight = 0,
				FontWeight = FontWeight,
				TextAlignment = ElementTextAlignment(),
				VerticalAlignment = VerticalAlignment.Center,
			};
			// Follow the cell's colours and font so selected rows stay readable and sizes match the other grids.
			foreach (var dp in new[] { Control.ForegroundProperty, Control.FontSizeProperty, Control.FontFamilyProperty })
				box.SetBinding(dp, new Binding(dp.Name) { Source = cell });

			if (Binding != null)
				BindingOperations.SetBinding(box, TextBox.TextProperty, OneWay(Binding));

			// The TextBox swallows the mouse-down that would normally select the row (and, on the Events tab,
			// expand its row details), so select the row ourselves without interfering with text selection.
			box.PreviewMouseLeftButtonDown += OnPreviewMouseLeftButtonDown;
			box.PreviewKeyDown += OnPreviewKeyDown;
			box.PreviewMouseMove += OnPreviewMouseMove;
			box.PreviewMouseLeftButtonUp += (s, e) => EndRowDrag();
			box.LostMouseCapture += (s, e) => EndRowDrag();
			HookRowDetails(DataGridOwner);
			return box;
		}

		// Row details (the Events tab's per-event field list) are shown only when exactly one row is selected, and
		// not while the mouse button is still down, so selecting several rows (drag / Shift / Ctrl) keeps them all
		// collapsed and a drag doesn't push rows away from the pointer. The grid's own mode (e.g. VisibleWhenSelected)
		// is remembered and used for the single-selection case.
		static readonly DependencyProperty DetailsModeProperty =
			DependencyProperty.RegisterAttached("DetailsMode", typeof(DataGridRowDetailsVisibilityMode?), typeof(SelectableTextColumn));

		static DataGrid _pressGrid;

		static void HookRowDetails(DataGrid grid) {
			if (grid == null || grid.RowDetailsTemplate == null || grid.GetValue(DetailsModeProperty) != null)
				return;
			grid.SetValue(DetailsModeProperty, (DataGridRowDetailsVisibilityMode?)grid.RowDetailsVisibilityMode);
			grid.SelectionChanged += (s, e) => {
				// SelectionChanged bubbles; ignore the nested row-details grid's selection changes.
				if (e.OriginalSource == grid)
					UpdateRowDetails(grid);
			};
			UpdateRowDetails(grid);
		}

		static void UpdateRowDetails(DataGrid grid) {
			if (!(grid.GetValue(DetailsModeProperty) is DataGridRowDetailsVisibilityMode mode))
				return;
			bool show = grid != _pressGrid && grid.SelectedItems.Count == 1;
			var wanted = show ? mode : DataGridRowDetailsVisibilityMode.Collapsed;
			if (grid.RowDetailsVisibilityMode != wanted)
				grid.RowDetailsVisibilityMode = wanted;
		}

		// Drag-to-select rows. A drag that stays inside the starting row is ordinary text selection (the TextBox
		// has captured the mouse). Once it crosses into another row of the same grid it becomes a row-range
		// selection from the starting row, and the text highlight is cleared.
		static DataGrid _dragGrid;
		static object _dragStart;
		static bool _rowDragging;

		static void OnPreviewMouseMove(object sender, MouseEventArgs e) {
			if (_dragGrid == null)
				return;
			if (e.LeftButton != MouseButtonState.Pressed) {
				EndRowDrag();
				return;
			}

			var row = RowAt(_dragGrid, e.GetPosition(_dragGrid));
			if (row == null || (!_rowDragging && row.Item == _dragStart))
				return;

			_rowDragging = true;
			SelectRange(_dragGrid, _dragStart, row.Item);
			((TextBox)sender).Select(0, 0);
			e.Handled = true;
		}

		static void EndRowDrag() {
			_dragGrid = null;
			_dragStart = null;
			_rowDragging = false;
			if (_pressGrid != null) {
				var released = _pressGrid;
				_pressGrid = null;
				UpdateRowDetails(released);
			}
		}

		// The row of `grid` (not of a nested row-details grid) under the point, if any.
		static DataGridRow RowAt(DataGrid grid, Point pt) {
			var d = grid.InputHitTest(pt) as DependencyObject;
			for (; d != null; d = VisualTreeHelper.GetParent(d)) {
				if (d is DataGridRow row && FindAncestor<DataGrid>(row) == grid)
					return row;
				if (d == grid)
					break;
			}
			return null;
		}

		static void SelectRange(DataGrid grid, object fromItem, object toItem) {
			int from = grid.Items.IndexOf(fromItem), to = grid.Items.IndexOf(toItem);
			if (from < 0 || to < 0)
				return;
			if (from > to) {
				var t = from; from = to; to = t;
			}
			grid.SelectedItems.Clear();
			for (int i = from; i <= to; i++)
				grid.SelectedItems.Add(grid.Items[i]);
		}

		// With no text highlighted, the TextBox still consumes the Ctrl+C key gesture (doing nothing), so the
		// grid's row copy never runs. Hand the copy to the grid instead. (Invoking ApplicationCommands.Copy
		// directly does fall through to the grid; only the keyboard path is swallowed - verified by probe.)
		static void OnPreviewKeyDown(object sender, KeyEventArgs e) {
			var box = (TextBox)sender;
			bool copyGesture = (e.Key == Key.C || e.Key == Key.Insert) && Keyboard.Modifiers == ModifierKeys.Control;
			if (!copyGesture || box.SelectionLength > 0)
				return;
			var grid = FindAncestor<DataGrid>(box);
			if (grid == null || grid.SelectedItems.Count == 0)
				return;
			ApplicationCommands.Copy.Execute(null, grid);
			e.Handled = true;
		}

		static T FindAncestor<T>(DependencyObject d) where T : DependencyObject {
			while (d != null && !(d is T))
				d = VisualTreeHelper.GetParent(d);
			return (T)d;
		}

		static void OnPreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e) {
			var d = (DependencyObject)sender;
			DataGridRow row = null;
			DataGrid grid = null;
			for (; d != null; d = VisualTreeHelper.GetParent(d)) {
				if (row == null && d is DataGridRow r)
					row = r;
				else if (d is DataGrid g) {
					grid = g;
					break;
				}
			}
			if (row == null || grid == null)
				return;

			EndRowDrag();
			bool alreadySoleSelection = Keyboard.Modifiers == ModifierKeys.None && grid.SelectedItems.Count == 1 && grid.SelectedItem == row.Item;
			if (!alreadySoleSelection) {
				_pressGrid = grid;      // hold row details collapsed until the button is released
				UpdateRowDetails(grid);
			}
			if (Keyboard.Modifiers == ModifierKeys.None && grid.SelectionMode == DataGridSelectionMode.Extended) {
				_dragGrid = grid;
				_dragStart = row.Item;
			}

			if (SelectFromClick(grid, row.Item, Keyboard.Modifiers)) {
				// Shift/Ctrl+click is row selection, not text selection: don't place a caret, and make sure the
				// clicked cell has focus with no text highlighted so Ctrl+C falls through to the grid's row copy.
				var box = (TextBox)sender;
				box.Focus();
				box.Select(0, 0);
				e.Handled = true;
			}
		}

		static readonly DependencyProperty AnchorProperty =
			DependencyProperty.RegisterAttached("Anchor", typeof(object), typeof(SelectableTextColumn));

		/// <summary>
		/// Row selection for a click that landed in a cell's TextBox (which would otherwise swallow it).
		/// Plain click selects the row; in Extended mode Ctrl toggles a row and Shift selects a range.
		/// Returns true when the click was a multi-select gesture.
		/// </summary>
		internal static bool SelectFromClick(DataGrid grid, object item, ModifierKeys modifiers) {
			bool extended = grid.SelectionMode == DataGridSelectionMode.Extended;
			var anchor = grid.GetValue(AnchorProperty);
			if (extended && (modifiers & ModifierKeys.Shift) != 0 && anchor != null && grid.Items.Contains(anchor)) {
				int from = grid.Items.IndexOf(anchor), to = grid.Items.IndexOf(item);
				if (from > to) {
					var t = from; from = to; to = t;
				}
				if ((modifiers & ModifierKeys.Control) == 0)
					grid.SelectedItems.Clear();
				for (int i = from; i <= to; i++)
					if (!grid.SelectedItems.Contains(grid.Items[i]))
						grid.SelectedItems.Add(grid.Items[i]);
				return true;
			}

			grid.SetValue(AnchorProperty, item);
			if (extended && (modifiers & ModifierKeys.Control) != 0) {
				if (grid.SelectedItems.Contains(item))
					grid.SelectedItems.Remove(item);
				else
					grid.SelectedItems.Add(item);
				return true;
			}

			if (grid.SelectedItems.Count != 1 || grid.SelectedItem != item)
				grid.SelectedItem = item;
			return false;
		}

		// The stock DataGrid copy (Ctrl+C with rows selected and no text highlighted) evaluates the raw property,
		// ignoring StringFormat (keyword masks came out as decimal). Copy what the cell displays instead.
		public override object OnCopyingCellClipboardContent(object item) {
			if (Binding == null || item == null)
				return base.OnCopyingCellClipboardContent(item);
			var probe = new TextBlock { DataContext = item };
			BindingOperations.SetBinding(probe, TextBlock.TextProperty, OneWay(Binding));
			return probe.Text;
		}

		// TextBox.Text binds TwoWay by default, which throws for model properties without a public setter
		// (e.g. EtwEvent.Symbol). Cells are display-only, so bind a OneWay copy of the column binding.
		BindingBase _oneWay;
		BindingBase OneWay(BindingBase source) {
			if (_oneWay != null)
				return _oneWay;
			if (!(source is Binding b))
				return _oneWay = source;
			var copy = new Binding {
				Path = b.Path,
				Mode = BindingMode.OneWay,
				StringFormat = b.StringFormat,
				Converter = b.Converter,
				ConverterParameter = b.ConverterParameter,
				ConverterCulture = b.ConverterCulture,
				TargetNullValue = b.TargetNullValue,
				FallbackValue = b.FallbackValue,
			};
			if (b.ElementName != null)
				copy.ElementName = b.ElementName;
			else if (b.RelativeSource != null)
				copy.RelativeSource = b.RelativeSource;
			else if (b.Source != null)
				copy.Source = b.Source;
			return _oneWay = copy;
		}

		TextAlignment ElementTextAlignment() {
			var setter = ElementStyle?.Setters.OfType<Setter>().FirstOrDefault(s => s.Property == TextBlock.TextAlignmentProperty);
			return setter?.Value is TextAlignment alignment ? alignment : TextAlignment.Left;
		}
	}
}
