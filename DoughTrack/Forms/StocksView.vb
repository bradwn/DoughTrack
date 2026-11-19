Imports DoughTrack.Data
Imports DoughTrack.Helpers
Imports DoughTrack.Models

''' <summary>
''' Inventory > Stocks: search, category and status filters, add, edit, and activate/deactivate.
''' Items are never deleted because recipes, sales and stock-ins point to them.
''' </summary>
Public Class StocksView
    Inherits UserControl

    Private ReadOnly _search As TextBox
    Private ReadOnly _category As ComboBox
    Private ReadOnly _status As ComboBox
    Private ReadOnly _message As Label
    Private ReadOnly _grid As DataGridView
    Private ReadOnly _split As SplitContainer

    Public Sub New()
        Dock = DockStyle.Fill
        BackColor = UiTheme.Content
        Padding = New Padding(4)

        Dim card As New Panel With {
            .Dock = DockStyle.Fill,
            .BackColor = UiTheme.Card,
            .Padding = New Padding(12)
        }

        Dim tools As New FlowLayoutPanel With {
            .Dock = DockStyle.Top,
            .Height = 46,
            .WrapContents = False,
            .FlowDirection = FlowDirection.LeftToRight
        }
        _search = New TextBox With {.Width = 220}
        _category = New ComboBox With {.DropDownStyle = ComboBoxStyle.DropDownList, .Width = 150}
        _category.Items.AddRange(New Object() {"All Categories", "Ingredients", "Supplies"})
        _category.SelectedIndex = 0
        _status = New ComboBox With {.DropDownStyle = ComboBoxStyle.DropDownList, .Width = 140}
        _status.Items.AddRange(New Object() {"All status", "Normal", "Low", "Out of Stock", "Inactive"})
        _status.SelectedIndex = 0
        Dim searchButton As Button = UiTheme.MakeButton("Search")
        Dim addButton As Button = UiTheme.MakeButton("Add Item")
        tools.Controls.Add(_search)
        tools.Controls.Add(_category)
        tools.Controls.Add(_status)
        tools.Controls.Add(searchButton)
        tools.Controls.Add(addButton)
        UiTheme.SetCue(_search, "Search items by name or ID...")

        _message = New Label With {
            .Dock = DockStyle.Bottom,
            .Height = 24,
            .ForeColor = UiTheme.TextMuted,
            .TextAlign = ContentAlignment.MiddleLeft
        }

        _grid = New DataGridView With {.Dock = DockStyle.Fill}
        UiTheme.StyleGrid(_grid)
        _grid.ReadOnly = False
        _grid.EditMode = DataGridViewEditMode.EditProgrammatically
        BuildColumns()

        _split = New SplitContainer With {
            .Dock = DockStyle.Fill,
            .Size = New Size(900, 600),
            .Orientation = Orientation.Vertical,
            .SplitterWidth = 8,
            .Panel1MinSize = 300,
            .Panel2MinSize = 400,
            .Panel2Collapsed = True
        }
        _split.Panel1.Controls.Add(_grid)
        card.Controls.Add(tools)
        card.Controls.Add(_message)
        card.Controls.Add(_split)
        card.Controls.SetChildIndex(_split, 0)
        Controls.Add(card)

        AddHandler searchButton.Click, Sub() ReloadGrid()
        AddHandler addButton.Click, AddressOf AddItem
        AddHandler _search.KeyDown,
            Sub(sender, e)
                If e.KeyCode = Keys.Enter Then
                    ReloadGrid()
                    e.SuppressKeyPress = True
                End If
            End Sub
        AddHandler _category.SelectedIndexChanged, Sub() ReloadGrid()
        AddHandler _status.SelectedIndexChanged, Sub() ReloadGrid()
        AddHandler _grid.CellContentClick, AddressOf GridClick

        UiTheme.StyleInputs(Me)
        ReloadGrid()
    End Sub

    Private Sub BuildColumns()
        _grid.Columns.Add(TextColumn("ItemName", "Item Name", 150))
        _grid.Columns.Add(TextColumn("Category", "Category", 90))
        _grid.Columns.Add(RightColumn("Quantity", "Quantity", 90))
        _grid.Columns.Add(RightColumn("Reorder", "Reorder Point", 90))
        _grid.Columns.Add(TextColumn("Status", "Status", 80))
        _grid.Columns.Add(ActionColumn("Edit", "Edit", "Actions"))
        _grid.Columns.Add(ActionColumn("StatusAction", "Deactivate", ""))
    End Sub

    Private Sub ReloadGrid()
        _grid.Rows.Clear()
        Dim category As String = ""
        If _category.SelectedIndex > 0 Then category = CStr(_category.SelectedItem)
        Dim wantedStatus As String = ""
        If _status.SelectedIndex > 0 Then wantedStatus = CStr(_status.SelectedItem)

        Dim items As List(Of InventoryItem)
        Try
            items = InventoryItemRepository.Search(_search.Text, category)
        Catch ex As Exception
            Debug.WriteLine("STOCKS LOAD ERROR: " & ex.ToString())
            _message.ForeColor = UiTheme.Danger
            _message.Text = "Unable to load inventory. Please check the database connection."
            Return
        End Try

        Dim shown As Integer = 0
        For Each item As InventoryItem In items
            Dim statusText As String = StockFormat.StatusText(item)
            If wantedStatus <> "" AndAlso statusText <> wantedStatus Then Continue For

            Dim rowIndex As Integer = _grid.Rows.Add(
                item.ItemName,
                item.Category,
                StockFormat.FormatQuantity(item.Quantity, item.Unit),
                StockFormat.FormatQuantity(item.ReorderPoint, item.Unit),
                statusText,
                "Edit",
                If(item.Status = "Active", "Deactivate", "Reactivate"))
            _grid.Rows(rowIndex).Tag = item
            _grid.Rows(rowIndex).Cells("Status").Style.ForeColor = StockFormat.StatusColor(statusText)
            _grid.Rows(rowIndex).Cells("Status").Style.Font = New Font("Segoe UI", 9.0!, FontStyle.Bold)
            If item.Status <> "Active" Then
                _grid.Rows(rowIndex).DefaultCellStyle.ForeColor = UiTheme.TextMuted
            End If
            shown += 1
        Next

        _message.ForeColor = UiTheme.TextMuted
        If shown = 0 Then
            _message.Text = "No inventory items match this search."
        Else
            _message.Text = shown.ToString() & If(shown = 1, " item", " items")
        End If
    End Sub

    Private Sub AddItem(sender As Object, e As EventArgs)
        Dim created As New InventoryItem With {.Status = "Active", .Category = "Ingredients", .Unit = "pcs"}
        Dim editor As New frmInventoryItemEdit(created)
        AddHandler editor.FormClosed,
            Sub()
                Dim saved As Boolean = editor.DialogResult = DialogResult.OK
                If IsDisposed OrElse _split.IsDisposed Then Return
                _split.Panel2.Controls.Clear()
                _split.Panel2Collapsed = True
                If saved Then ReloadGrid()
            End Sub
        _split.Panel2Collapsed = False
        Dim maxDistance As Integer = _split.ClientSize.Width - _split.Panel2MinSize - _split.SplitterWidth
        If maxDistance >= _split.Panel1MinSize Then
            _split.SplitterDistance = Math.Max(_split.Panel1MinSize, Math.Min(maxDistance, _split.ClientSize.Width - 500))
        End If
        UiTheme.EmbedForm(_split.Panel2, editor)
    End Sub

    Private Sub GridClick(sender As Object, e As DataGridViewCellEventArgs)
        If e.RowIndex < 0 Then Return
        Dim item As InventoryItem = TryCast(_grid.Rows(e.RowIndex).Tag, InventoryItem)
        If item Is Nothing Then Return
        Dim columnName As String = _grid.Columns(e.ColumnIndex).Name

        If columnName = "Edit" Then
            ' Edit a copy so a cancelled dialog does not change the row shown.
            Dim copy As New InventoryItem With {
                .InventoryItemId = item.InventoryItemId,
                .ItemName = item.ItemName,
                .Category = item.Category,
                .Quantity = item.Quantity,
                .Unit = item.Unit,
                .ReorderPoint = item.ReorderPoint,
                .UnitCost = item.UnitCost,
                .Status = item.Status
            }
            Using editor As New frmInventoryItemEdit(copy)
                If editor.ShowDialog(FindForm()) = DialogResult.OK Then ReloadGrid()
            End Using
        ElseIf columnName = "StatusAction" Then
            ToggleStatus(item)
        End If
    End Sub

    Private Sub ToggleStatus(item As InventoryItem)
        Dim makeInactive As Boolean = (item.Status = "Active")
        Dim question As String
        If makeInactive Then
            question = "Deactivate """ & item.ItemName & """?" & vbCrLf & vbCrLf &
                       "It stays in the database for recipes and past records, but it can no longer receive new stock-in and will not appear in Low Stock."
        Else
            question = "Reactivate """ & item.ItemName & """?"
        End If
        If Not UiTheme.Confirm(FindForm(), question) Then Return
        Try
            InventoryItemRepository.SetStatus(item.InventoryItemId, If(makeInactive, "Inactive", "Active"))
            ReloadGrid()
        Catch ex As Exception
            Debug.WriteLine("INVENTORY STATUS ERROR: " & ex.ToString())
            UiTheme.Notify(FindForm(), "Unable to change the status of this item.")
        End Try
    End Sub

    Private Shared Function TextColumn(name As String, header As String, weight As Single) As DataGridViewTextBoxColumn
        Return New DataGridViewTextBoxColumn With {
            .Name = name, .HeaderText = header, .ReadOnly = True, .FillWeight = weight
        }
    End Function

    Private Shared Function RightColumn(name As String, header As String, weight As Single) As DataGridViewTextBoxColumn
        Dim column As DataGridViewTextBoxColumn = TextColumn(name, header, weight)
        column.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight
        Return column
    End Function

    Private Shared Function ActionColumn(name As String, text As String, header As String) As DataGridViewButtonColumn
        Return New DataGridViewButtonColumn With {
            .Name = name,
            .HeaderText = header,
            .Text = text,
            .UseColumnTextForButtonValue = False,
            .AutoSizeMode = DataGridViewAutoSizeColumnMode.None,
            .Width = 100,
            .FlatStyle = FlatStyle.Flat
        }
    End Function

End Class
