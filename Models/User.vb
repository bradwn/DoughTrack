Namespace Models

    ''' <summary>
    ''' One row of the users table, as a VB.NET object.
    ''' </summary>
    Public Class User
        Public Property UserId As Integer
        Public Property Username As String
        Public Property PasswordHash As String
        Public Property FullName As String
        Public Property Role As String = "Admin"
    End Class

End Namespace