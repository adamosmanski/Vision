using System;
using System.Collections.Generic;
using System.Text;

using Microsoft.Win32;

namespace Vision.Desktop.Services;

public sealed class FilePickerService : IFilePickerService
{
    public string? PickFile(string title, string filter)
    {
        var dialog = new OpenFileDialog { Title = title, Filter = filter };
        return dialog.ShowDialog() == true ? dialog.FileName : null;
    }
}
