using Microsoft.WindowsAPICodePack.Shell;
using Microsoft.WindowsAPICodePack.Shell.PropertySystem;
using Microsoft.Win32;
using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Drawing;
using System.Drawing.Imaging;
namespace SWXRenameDropper
{
    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    public partial class MainWindow : Window
    {
        public ObservableCollection<FileItem> GermanFiles { get; } = new();
        public ObservableCollection<FileItem> EnglishFiles { get; } = new();

        private string? _germanFolder;
        private string? _englishFolder;

        private static string MappingFileName => Path.Combine(
            AppDomain.CurrentDomain.BaseDirectory, 
            "FileMapping.txt");

        public MainWindow()
        {
            InitializeComponent();
            DataContext = this;
            LoadMappings();
        }

        // -------- folder pickers --------
        private void PickGermanFolder_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new System.Windows.Forms.FolderBrowserDialog();
            var r = dlg.ShowDialog();
            if (r == System.Windows.Forms.DialogResult.OK)
            {
                _germanFolder = dlg.SelectedPath;
                LoadFolder(_germanFolder, GermanFiles);
            }
        }

        private void PickEnglishFolder_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new System.Windows.Forms.FolderBrowserDialog();
            var r = dlg.ShowDialog();
            if (r == System.Windows.Forms.DialogResult.OK)
            {
                _englishFolder = dlg.SelectedPath;
                LoadFolder(_englishFolder, EnglishFiles);
            }
        }

        // -------- load files with thumbnails --------
        private static readonly string[] SwxExts = new[]
        {
            ".sldprt", ".sldasm", ".slddrw", ".sldlfp", ".sldprt.1", ".sldasm.1" // include variants if needed
        };

        private void LoadFolder(string folder, ObservableCollection<FileItem> target)
        {
            target.Clear();
            if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder)) return;

            try
            {
                var files = Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories)
                    .Where(f => SwxExts.Contains(Path.GetExtension(f), StringComparer.OrdinalIgnoreCase))
                    .ToList(); // Materialize to avoid issues with enumeration

                foreach (var path in files)
                {
                    try
                    {
                        var thumbnail = GetShellThumbnail(path);
                        target.Add(new FileItem(path, thumbnail));
                    }
                    catch
                    {
                        // If thumbnail fails, add file with placeholder
                        var placeholder = new WriteableBitmap(168, 128, 96, 96, PixelFormats.Bgra32, null);
                        placeholder.Freeze();
                        target.Add(new FileItem(path, placeholder));
                    }
                }

                // Update file count display
                if (target == GermanFiles)
                {
                    GermanCount.Text = $"({target.Count} files)";
                }
                else if (target == EnglishFiles)
                {
                    EnglishCount.Text = $"({target.Count} files)";
                }

                // Apply existing mappings to newly loaded files
                if (File.Exists(MappingFileName))
                {
                    var mappings = new HashSet<string>();
                    foreach (var line in File.ReadAllLines(MappingFileName))
                    {
                        if (string.IsNullOrWhiteSpace(line)) continue;
                        var parts = line.Split(',');
                        if (parts.Length >= 2)
                        {
                            mappings.Add(parts[0].Trim());
                            mappings.Add(parts[1].Trim());
                        }
                    }

                    foreach (var item in target)
                    {
                        if (mappings.Contains(item.Path))
                        {
                            item.IsMapped = true;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show($"Error loading folder: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private ImageSource GetShellThumbnail(string path)
        {
            try
            {
                using var shellFile = ShellFile.FromFilePath(path);
                // Large (256px) – Explorer-quality thumbnail (requires SWX thumbnail handler)
                var bmp = shellFile.Thumbnail.LargeBitmap; // System.Drawing.Bitmap
                if (bmp != null)
                {
                    using var mem = new MemoryStream();
                    bmp.Save(mem, System.Drawing.Imaging.ImageFormat.Png);
                    mem.Position = 0;
                    var img = new BitmapImage();
                    img.BeginInit();
                    img.CacheOption = BitmapCacheOption.OnLoad;
                    img.StreamSource = mem;
                    img.EndInit();
                    img.Freeze();
                    return img;
                }
            }
            catch { /* fallback below */ }

            // Fallback: create a simple placeholder image
            var placeholder = new WriteableBitmap(168, 128, 96, 96, PixelFormats.Bgra32, null);
            placeholder.Freeze();
            return placeholder;
        }

        // -------- drag from German --------
        private System.Windows.Point _dragStart;
        private bool _isDragging;

        private void GermanList_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            _dragStart = e.GetPosition(GermanList);
            _isDragging = false;
        }

        private void GermanList_PreviewMouseMove(object sender, System.Windows.Input.MouseEventArgs e)
        {
            if (e.LeftButton != MouseButtonState.Pressed || _isDragging) return;

            var pos = e.GetPosition(GermanList);
            if ((Math.Abs(pos.X - _dragStart.X) > SystemParameters.MinimumHorizontalDragDistance) ||
                (Math.Abs(pos.Y - _dragStart.Y) > SystemParameters.MinimumVerticalDragDistance))
            {
                // Find the item under the cursor
                var item = GermanList.InputHitTest(_dragStart) as DependencyObject;
                var fileItem = item != null ? FindBoundItem<FileItem>(item) : null;
                
                if (fileItem != null)
                {
                    _isDragging = true;
                    GermanList.SelectedItem = fileItem;
                    var data = new System.Windows.DataObject("application/x-fileitem", fileItem);
                    DragDrop.DoDragDrop(GermanList, data, System.Windows.DragDropEffects.Link);
                    _isDragging = false;
                }
            }
        }

        private void EnglishList_DragEnter(object sender, System.Windows.DragEventArgs e)
        {
            e.Effects = e.Data.GetDataPresent("application/x-fileitem") ? System.Windows.DragDropEffects.Link : System.Windows.DragDropEffects.None;
            e.Handled = true;
        }

        private void EnglishList_DragOver(object sender, System.Windows.DragEventArgs e)
        {
            e.Effects = e.Data.GetDataPresent("application/x-fileitem") ? System.Windows.DragDropEffects.Link : System.Windows.DragDropEffects.None;
            e.Handled = true;
        }

        // -------- drop onto English tile --------
        private void EnglishList_Drop(object sender, System.Windows.DragEventArgs e)
        {
            if (!e.Data.GetDataPresent("application/x-fileitem")) return;

            var germanItem = e.Data.GetData("application/x-fileitem") as FileItem;
            if (germanItem == null) return;

            // Hit-test: find the English item under cursor
            var pos = e.GetPosition(EnglishList);
            var element = EnglishList.InputHitTest(pos) as DependencyObject;
            var englishItem = element != null ? FindBoundItem<FileItem>(element) : null;
            
            if (englishItem == null)
            {
                // If dropped on empty space, show message with just the dropped file
                System.Windows.MessageBox.Show($"\"{germanItem.Path}\" was dropped on (empty space)", "Drop", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            // Mark both files as mapped
            germanItem.IsMapped = true;
            englishItem.IsMapped = true;

            // Save mapping to file
            SaveMapping(germanItem.Path, englishItem.Path);

            // Show popup with both paths
            var message = $"\"{germanItem.Path}\" was dropped on \"{englishItem.Path}\"";
            System.Windows.MessageBox.Show(message, "Drop", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        // -------- save mapping to file --------
        private void SaveMapping(string germanPath, string englishPath)
        {
            try
            {
                // Use comma separator
                var mappingLine = $"{germanPath},{englishPath}";
                var filePath = MappingFileName;
                
                // Ensure directory exists
                var directory = Path.GetDirectoryName(filePath);
                if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
                {
                    Directory.CreateDirectory(directory);
                }
                
                File.AppendAllText(filePath, mappingLine + Environment.NewLine);
                
                // Debug: Show where file was saved (optional, can remove later)
                System.Diagnostics.Debug.WriteLine($"Mapping saved to: {filePath}");
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show($"Failed to save mapping to {MappingFileName}:\n{ex.Message}\n\nStack trace:\n{ex.StackTrace}", 
                    "Error Saving Mapping", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        // -------- load mappings from file --------
        private void LoadMappings()
        {
            if (!File.Exists(MappingFileName)) return;

            try
            {
                var mappings = new HashSet<string>();
                foreach (var line in File.ReadAllLines(MappingFileName))
                {
                    if (string.IsNullOrWhiteSpace(line)) continue;
                    // Use comma separator
                    var parts = line.Split(',');
                    if (parts.Length >= 2)
                    {
                        mappings.Add(parts[0].Trim());
                        mappings.Add(parts[1].Trim());
                    }
                }

                // Apply mappings to loaded files
                ApplyMappings(mappings);
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show($"Failed to load mappings: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        // -------- apply mappings to current file lists --------
        private void ApplyMappings(HashSet<string> mappedPaths)
        {
            foreach (var item in GermanFiles)
            {
                if (mappedPaths.Contains(item.Path))
                {
                    item.IsMapped = true;
                }
            }

            foreach (var item in EnglishFiles)
            {
                if (mappedPaths.Contains(item.Path))
                {
                    item.IsMapped = true;
                }
            }
        }

        // Walk up visual tree to get the DataContext (FileItem) from the tile under cursor
        private T? FindBoundItem<T>(DependencyObject? start) where T : class
        {
            var cur = start;
            while (cur != null)
            {
                if (cur is FrameworkElement fe && fe.DataContext is T t) return t;
                cur = System.Windows.Media.VisualTreeHelper.GetParent(cur);
            }
            return null;
        }
    }
}