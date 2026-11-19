Imports Microsoft.VisualBasic.ApplicationServices
Imports DoughTrack.Helpers

Namespace My
    Partial Friend Class MyApplication

        Public Sub SwitchToMain()
            Dim previous As Form = Me.MainForm
            Dim nextMain As New frmMain()
            Me.MainForm = nextMain
            nextMain.Show()
            nextMain.Activate()
            If previous IsNot Nothing AndAlso previous IsNot nextMain AndAlso Not previous.IsDisposed Then
                previous.Close()
            End If
        End Sub

        Public Sub SwitchToLogin()
            Session.Logout()
            Dim previous As Form = Me.MainForm
            Dim nextLogin As New frmLogin()
            Me.MainForm = nextLogin
            nextLogin.Show()
            nextLogin.Activate()
            If previous IsNot Nothing AndAlso previous IsNot nextLogin AndAlso Not previous.IsDisposed Then
                previous.Close()
            End If
        End Sub

    End Class
End Namespace
