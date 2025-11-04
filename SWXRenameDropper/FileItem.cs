using System;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Media;

namespace SWXRenameDropper
{
    public class FileItem : INotifyPropertyChanged
    {
        private bool _isMapped;

        public string Path { get; }
        public string Name => System.IO.Path.GetFileName(Path);
        public ImageSource Thumbnail { get; }
        public bool IsMapped
        {
            get => _isMapped;
            set
            {
                if (_isMapped != value)
                {
                    _isMapped = value;
                    OnPropertyChanged();
                }
            }
        }

        public FileItem(string path, ImageSource thumbnail)
        {
            Path = path;
            Thumbnail = thumbnail;
        }

        public event PropertyChangedEventHandler? PropertyChanged;

        protected virtual void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
