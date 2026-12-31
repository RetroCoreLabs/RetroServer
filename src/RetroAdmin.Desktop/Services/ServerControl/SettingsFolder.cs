//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs
// RetroFS -- Accessing yesterday's data with today's standards
//

using System;
using System.IO;
using RetroFrame.Storage;

namespace RetroAdmin.Desktop.Services.ServerControl;

/// <summary>
/// Where RetroAdmin keeps its own settings files: the Settings folder in its home folder, %USERPROFILE%\RetroAdmin
/// (UI style guide section 17, RetroFrame's AppFolders).
/// </summary>
/// <remarks>
/// They used to be in %APPDATA%\RetroAdmin, and before that, when the program was called RetroServe, in
/// %APPDATA%\RetroServe. A file that exists only in an old folder is copied to the new one the first time it is asked
/// for, so the saved server address and theme are kept; the old folders are left as they were. When a file does not fit
/// in the free space, the old one stays in use.
/// </remarks>
public static class SettingsFolder
{
    /// <summary>
    /// The folder name under %APPDATA% when the program was called RetroServe.
    /// </summary>
    public const string OldName = "RetroServe";

    /// <summary>
    /// The app's name: its home folder and its hidden local folder.
    /// </summary>
    public const string Name = "RetroAdmin";

    /// <summary>
    /// Gets or sets the app's folders; set once at start, a test gives its own.
    /// </summary>
    public static AppFolders Folders { get; set; } = AppFolders.For(Name);

    /// <summary>
    /// The full path of one settings file, copied over from an old folder if only that has it.
    /// </summary>
    /// <param name="fileName">
    /// The file name, for example ui-settings.json.
    /// </param>
    /// <returns>
    /// The path in the home folder's Settings folder, or the old one when the file did not fit.
    /// </returns>
    public static string PathOf(string fileName)
    {
        return PathOf(Folders, Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), fileName);
    }

    /// <summary>
    /// The same, with given folders (for the tests).
    /// </summary>
    /// <param name="folders">
    /// The app's folders; their old folder is %APPDATA%\RetroAdmin.
    /// </param>
    /// <param name="appData">
    /// The folder that holds the old RetroServe folder.
    /// </param>
    /// <param name="fileName">
    /// The file name.
    /// </param>
    /// <returns>
    /// The path to read and write.
    /// </returns>
    public static string PathOf(AppFolders folders, string appData, string fileName)
    {
        string file = Path.Combine(folders.Settings, fileName);
        try
        {
            if (File.Exists(file))
                return file;
            CopyResult copied = folders.CopyOld(fileName, folders.Settings);
            if (copied.Outcome != CopyOutcome.NoOldFile)
                return copied.UsePath;
            string oldest = Path.Combine(appData, OldName, fileName);
            if (File.Exists(oldest))
            {
                Directory.CreateDirectory(folders.Settings);
                File.Copy(oldest, file);
            }
        }
        catch (IOException)
        {
            // Not copied: the program starts with defaults, the same as when a file is unreadable.
        }
        catch (UnauthorizedAccessException)
        {
            // The same.
        }

        return file;
    }
}
