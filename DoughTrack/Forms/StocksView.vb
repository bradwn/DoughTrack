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

    Public Sub New()
        Dock = DockStyle.Fill
        BackColor = UiTheme.Content
        Padding = New Padding(16)

        Dim card As New Panel With {
            .Dock = DockStyle.Fill,
            .BackColor = UiTheme.Card,
            .Padding = New Padding(16)
        }

        Dim tools As New FlowLayoutPanel With {
            .Dock = DockStyle.Top,
            .Height = 46,
            .WrapContents = False,
            .FlowDirection = FlowDirection.LeftToRight
        }
        _search = New TextBox With {.Width = 220}
        _category = New ComboBox With {.DropDownStyle = ComboBoxStyle.DropDownList, .Width = 150}
        LoadCategoryFilter()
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
        UiTheme.SetCue(_search, "Search items...")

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

        Dim actions As New FlowLayoutPanel With {.Dock = DockStyle.Top, .Height = 46, .WrapContents = False}
        Dim editButton As Button = UiTheme.MakeButton("Edit")
        Dim statusButton As Button = UiTheme.MakeDangerButton("Deactivate / Reactivate")
        editButton.Enabled = False : statusButton.Enabled = False
        actions.Controls.Add(editButton) : actions.Controls.Add(statusButton)
        card.Controls.Add(tools)
        card.Controls.Add(actions)
        card.Controls.Add(_message)
        card.Controls.Add(_grid)
        card.Controls.SetChildIndex(_grid, 0)
        card.Controls.SetChildIndex(actions, 1)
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
        AddHandler _grid.SelectionChanged, Sub() UpdateActionButtons(editButton, statusButton)
        AddHandler editButton.Click, Sub() RunSelectedAction("Edit")
        AddHandler statusButton.Click, Sub() RunSelectedAction("StatusAction")

        UiTheme.StyleInputs(Me)
        ReloadGrid()
    End Sub

    Private Sub BuildColumns()
        _grid.Columns.Add(TextColumn("Code", "ID", 60))
        _grid.Columns.Add(TextColumn("ItemName", "Item Name", 150))
        _grid.Columns.Add(TextColumn("Category", "Category", 90))
        _grid.Columns.Add(RightColumn("Quantity", "Quantity", 90))
        _grid.Columns.Add(RightColumn("Reorder", "Reorder Point", 90))
        _grid.Columns.Add(TextColumn("Status", "Status", 80))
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
                StockFormat.ItemCode(item),
                item.ItemName,
                item.Category,
                StockFormat.FormatQuantity(item.Quantity, item.Unit),
                StockFormat.FormatQuantity(item.ReorderPoint, item.Unit),
                statusText)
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

    ' Categories can be added from the Add/Edit Item form, so the filter is read from the database.
    Private Sub LoadCategoryFilter()
        Dim previous As String = If(_category.SelectedItem Is Nothing, "", CStr(_category.SelectedItem))
        _category.Items.Clear()
        _category.Items.Add("All Categories")
        Try
            For Each name As String In LookupRepository.GetInventoryCategories()
                _category.Items.Add(name)
            Next
        Catch ex As Exception
            Debug.WriteLine("CATEGORY FILTER ERROR: " & ex.ToString())
            _category.Items.Add("Ingredients")
            _category.Items.Add("Supplies")
        End Try
        Dim index As Integer = If(previous = "", 0, _category.Items.IndexOf(previous))
        _category.SelectedIndex = If(index < 0, 0, index)
    End Sub

    Private Sub AddItem(sender As Object, e As EventArgs)
        Dim created As New InventoryItem With {.Status = "Active", .Category = "Ingredients", .Unit = "pcs"}
        Using editor As New frmInventoryItemEdit(created)
            If editor.ShowDialog(FindForm()) = DialogResult.OK Then
                LoadCategoryFilter()
                ReloadGrid()
            End If
        End Using
    End Sub

    Private Sub UpdateActionButtons(editButton As Button, statusButton As Button)
        Dim item As InventoryItem = If(_grid.CurrentRow Is Nothing, Nothing, TryCast(_grid.CurrentRow.Tag, InventoryItem))
        editButton.Enabled = item IsNot Nothing
        statusButton.Enabled = item IsNot Nothing
        If item IsNot Nothing Then statusButton.Text = If(item.Status = "Active", "Deactivate", "Reactivate")
    End Sub

    Private Sub RunSelectedAction(action As String)
        If _grid.CurrentRow Is Nothing Then Return
        Dim item As InventoryItem = TryCast(_grid.CurrentRow.Tag, InventoryItem)
        If item Is Nothing Then Return
        If action = "Edit" Then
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
                If editor.ShowDialog(FindForm()) = DialogResult.OK Then
                    LoadCategoryFilter()
                    ReloadGrid()
                End If
            End Using
        ElseIf action = "StatusAction" Then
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



End Class
