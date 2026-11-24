Imports System.Data
Imports DoughTrack.Data
Imports DoughTrack.Helpers

''' <summary>Current low-stock notifications, calculated from inventory_items.</summary>
Public Class NotificationsView
    Inherits Form

    Private ReadOnly _grid As DataGridView
    Private ReadOnly _status As Label

    Public Sub New()
        Text = "Inventory Notifications"
        StartPosition = FormStartPosition.CenterParent
        FormBorderStyle = FormBorderStyle.Sizable
        MinimumSize = New Size(650, 360)
        Size = New Size(820, 500)
        BackColor = UiTheme.Content

        Dim card As New Panel With {.Dock = DockStyle.Fill, .Padding = New Padding(16), .BackColor = UiTheme.Card}
        Dim header As Panel = UiTheme.MakeSectionHeader("Low-stock alerts")
        _status = New Label With {.Dock = DockStyle.Bottom, .Height = 32, .TextAlign = ContentAlignment.MiddleLeft, .ForeColor = UiTheme.TextMuted}
        _grid = New DataGridView With {.Dock = DockStyle.Fill}
        UiTheme.StyleGrid(_grid)
        card.Controls.Add(_status)
        card.Controls.Add(_grid)
        card.Controls.Add(header)
        card.Controls.SetChildIndex(_grid, 0)
        Controls.Add(card)
        AddHandler Shown, AddressOf LoadAlerts
    End Sub

    Private Sub LoadAlerts(sender As Object, e As EventArgs)
        Try
            _grid.DataSource = InventoryItemRepository.GetLowStock()
            _status.Text = _grid.Rows.Count.ToString() & " active low-stock notification(s)."
            If _grid.Columns.Contains("On hand") Then _grid.Columns("On hand").DefaultCellStyle.Format = "#,##0.###"
            If _grid.Columns.Contains("Reorder point") Then _grid.Columns("Reorder point").DefaultCellStyle.Format = "#,##0.###"
        Catch ex As Exception
            _status.ForeColor = UiTheme.Danger
            _status.Text = "Unable to load inventory notifications. Check the database connection."
            Debug.WriteLine("NOTIFICATIONS LOAD ERROR: " & ex.ToString())
        End Try
    End Sub
End Class
