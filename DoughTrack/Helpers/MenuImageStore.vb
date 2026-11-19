Imports System.IO

Namespace Helpers

    ''' <summary>
    ''' Copies menu photos into MenuImages and resolves the stored path.
    ''' </summary>
    Public Module MenuImageStore

        Private ReadOnly AllowedExtensions As String() = {".jpg", ".jpeg", ".png", ".bmp", ".gif"}

        Public Function SaveCopy(sourcePath As String) As String
            If String.IsNullOrWhiteSpace(sourcePath) OrElse Not File.Exists(sourcePath) Then
                Throw New IOException("Choose an image file that exists.")
            End If

            Dim extension As String = Path.GetExtension(sourcePath).ToLowerInvariant()
            If Not AllowedExtensions.Contains(extension) Then
                Throw New IOException("Use a jpg, png, bmp, or gif image.")
            End If

            Dim folder As String = GetImageFolder()
            Dim fileName As String = DateTime.Now.ToString("yyyyMMddHHmmssfff") & extension
            File.Copy(sourcePath, Path.Combine(folder, fileName), False)

            Dim stored As String = Path.Combine("MenuImages", fileName)
            If stored.Length > 255 Then
                Throw New IOException("The image path is too long to store.")
            End If
            Return stored
        End Function

        Public Function Resolve(storedPath As String) As String
            If String.IsNullOrWhiteSpace(storedPath) Then Return ""
            If Path.IsPathRooted(storedPath) AndAlso File.Exists(storedPath) Then Return storedPath

            Dim legacyPath As String = If(Path.IsPathRooted(storedPath),
                                          storedPath,
                                          Path.Combine(AppContext.BaseDirectory, storedPath))
            If File.Exists(legacyPath) Then Return legacyPath

            Dim sharedPath As String = Path.Combine(GetImageFolder(), Path.GetFileName(storedPath))
            If File.Exists(sharedPath) Then Return sharedPath
            Return legacyPath
        End Function

        Private Function GetImageFolder() As String
            Dim folder As String = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "DoughTrack",
                "MenuImages")
            Directory.CreateDirectory(folder)
            Return folder
        End Function

    End Module

End Namespace
