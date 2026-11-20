Imports DoughTrack.Data
Imports DoughTrack.Helpers
Imports DoughTrack.Models

''' <summary>
''' Expenses: search, category and date filters, add, view, edit, and delete.
''' The Dashboard's Today's Expense reads the same expenses table.
''' </summary>
Public Class ExpensesView
    Inherits UserControl

    Private ReadOnly _search As TextBox
    Private ReadOnly _category As ComboBox
    Private ReadOnly _from As DateTimePicker
    Private ReadOnly _to As DateTimePicker
    Private ReadOnly _message As Label
    Private ReadOnly _grid As DataGridView
    Private _loadingFilters As Boolean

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
            .Height = 88,
            .WrapContents = True,
            .FlowDirection = FlowDirection.LeftToRight
        }
        _search = New TextBox With {.Width = 240}
        _category = New ComboBox With {.DropDownStyle = ComboBoxStyle.DropDownList, .Width = 170}
        ' ShowCheckBox: the date filter is off until the box is ticked.
        _from = New DateTimePicker With {.Format = DateTimePickerFormat.Short, .ShowCheckBox = True, .Checked = False, .Width = 130}
        _to = New DateTimePicker With {.Format = DateTimePickerFormat.Short, .ShowCheckBox = True, .Checked = False, .Width = 130}
        Dim searchButton As Button = UiTheme.MakeButton("Search")
        Dim clearButton As Button = UiTheme.MakeButton("Clear Filters")
        Dim addButton As Button = UiTheme.MakeButton("Add Expenses")

        tools.Controls.Add(_search)
        tools.Controls.Add(_category)
        tools.Controls.Add(searchButton)
        tools.Controls.Add(addButton)
        UiTheme.SetCue(_search, "Search expenses...")
        tools.SetFlowBreak(addButton, True)
        tools.Controls.Add(New Label With {.Text = "From", .AutoSize = True, .Padding = New Padding(0, 8, 6, 0)})
        tools.Controls.Add(_from)
        tools.Controls.Add(New Label With {.Text = "To", .AutoSize = True, .Padding = New Padding(12, 8, 6, 0)})
        tools.Controls.Add(_to)
        tools.Controls.Add(clearButton)

        _message = New Label With {
            .Dock = DockStyle.Bottom,
            .Height = 26,
            .ForeColor = UiTheme.TextMuted,
            .TextAlign = ContentAlignment.MiddleLeft
        }

        _grid = New DataGridView With {.Dock = DockStyle.Fill}
        UiTheme.StyleGrid(_grid)
        _grid.ReadOnly = False
        _grid.EditMode = DataGridViewEditMode.EditProgrammatically
        BuildColumns()

        Dim actions As New FlowLayoutPanel With {.Dock = DockStyle.Top, .Height = 46, .WrapContents = False}
        Dim viewButton As Button = UiTheme.MakeSecondaryButton("View")
        Dim editButton As Button = UiTheme.MakeButton("Edit")
        Dim deleteButton As Button = UiTheme.MakeDangerButton("Delete")
        viewButton.Enabled = False : editButton.Enabled = False : deleteButton.Enabled = False
        actions.Controls.Add(viewButton) : actions.Controls.Add(editButton) : actions.Controls.Add(deleteButton)
        card.Controls.Add(tools)
        card.Controls.Add(actions)
        card.Controls.Add(_message)
        card.Controls.Add(_grid)
        card.Controls.SetChildIndex(_grid, 0)
        card.Controls.SetChildIndex(actions, 1)
        Controls.Add(card)

        AddHandler searchButton.Click, Sub() ReloadGrid()
        AddHandler addButton.Click, AddressOf AddExpense
        AddHandler clearButton.Click, AddressOf ClearFilters
        AddHandler _search.KeyDown,
            Sub(sender, e)
                If e.KeyCode = Keys.Enter Then
                    ReloadGrid()
                    e.SuppressKeyPress = True
                End If
            End Sub
        AddHandler _category.SelectedIndexChanged,
            Sub()
                If Not _loadingFilters Then ReloadGrid()
            End Sub
        AddHandler _from.ValueChanged, Sub() ReloadGrid()
        AddHandler _to.ValueChanged, Sub() ReloadGrid()
        AddHandler _grid.SelectionChanged, Sub() UpdateActionButtons(viewButton, editButton, deleteButton)
        AddHandler viewButton.Click, Sub() RunSelectedAction("View")
        AddHandler editButton.Click, Sub() RunSelectedAction("Edit")
        AddHandler deleteButton.Click, Sub() RunSelectedAction("Delete")

        UiTheme.StyleInputs(Me)
        LoadCategories()
        ReloadGrid()
    End Sub

    Private Sub BuildColumns()
        _grid.Columns.Add(TextColumn("ExpenseId", "ID", 40, False))
        _grid.Columns.Add(TextColumn("ExpenseDate", "Date", 80, False))
        _grid.Columns.Add(TextColumn("Category", "Category", 90, False))
        _grid.Columns.Add(TextColumn("Amount", "Amount", 80, True))
        _grid.Columns.Add(TextColumn("Description", "Description", 160, False))
    End Sub

    Private Sub LoadCategories()
        _loadingFilters = True
        Dim selected As String = ""
        If _category.SelectedIndex > 0 Then selected = CStr(_category.SelectedItem)
        _category.Items.Clear()
        _category.Items.Add("All Categories")
        Try
            For Each category As String In ExpenseRepository.GetCategories()
                _category.Items.Add(category)
            Next
        Catch ex As Exception
            Debug.WriteLine("EXPENSE FILTER ERROR: " & ex.ToString())
        End Try
        Dim index As Integer = _category.Items.IndexOf(selected)
        _category.SelectedIndex = If(index >= 0, index, 0)
        _loadingFilters = False
    End Sub

    Private Sub ReloadGrid()
        _grid.Rows.Clear()

        Dim category As String = ""
        If _category.SelectedIndex > 0 Then category = CStr(_category.SelectedItem)
        Dim fromDate As Date? = If(_from.Checked, CType(_from.Value.Date, Date?), Nothing)
        Dim toDate As Date? = If(_to.Checked, CType(_to.Value.Date, Date?), Nothing)

        If fromDate.HasValue AndAlso toDate.HasValue AndAlso fromDate.Value > toDate.Value Then
            _message.ForeColor = UiTheme.Danger
            _message.Text = "The From date must not be after the To date."
            Return
        End If

        Dim expenses As List(Of Expense)
        Try
            expenses = ExpenseRepository.Search(_search.Text, category, fromDate, toDate)
        Catch ex As Exception
            Debug.WriteLine("EXPENSE LOAD ERROR: " & ex.ToString())
            _message.ForeColor = UiTheme.Danger
            _message.Text = "Unable to load expenses. Please check the database connection."
            Return
        End Try

        Dim total As Decimal = 0D
        For Each expense As Expense In expenses
            Dim rowIndex As Integer = _grid.Rows.Add(
                expense.ExpenseId,
                expense.ExpenseDate.ToString("MMM d, yyyy"),
                expense.Category,
                UiTheme.FormatMoney(expense.Amount),
                expense.Description)
            _grid.Rows(rowIndex).Tag = expense
            total += expense.Amount
        Next

        _message.ForeColor = UiTheme.TextMuted
        If expenses.Count = 0 Then
            _message.Text = "No expenses match this search."
        Else
            _message.Text = expenses.Count.ToString() & If(expenses.Count = 1, " expense", " expenses") &
                            "  |  Total " & UiTheme.FormatMoney(total)
        End If
    End Sub

    Private Sub ClearFilters(sender As Object, e As EventArgs)
        _search.Clear()
        _from.Checked = False
        _to.Checked = False
        _loadingFilters = True
        _category.SelectedIndex = 0
        _loadingFilters = False
        ReloadGrid()
    End Sub

    Private Sub AddExpense(sender As Object, e As EventArgs)
        Using editor As New frmExpenseEdit(ExpenseFormMode.AddNew, New Expense())
            If editor.ShowDialog(FindForm()) = DialogResult.OK Then
                LoadCategories()
                ReloadGrid()
            End If
        End Using
    End Sub

    Private Sub UpdateActionButtons(viewButton As Button, editButton As Button, deleteButton As Button)
        Dim selected As Boolean = _grid.CurrentRow IsNot Nothing AndAlso TryCast(_grid.CurrentRow.Tag, Expense) IsNot Nothing
        viewButton.Enabled = selected : editButton.Enabled = selected : deleteButton.Enabled = selected
    End Sub

    Private Sub RunSelectedAction(action As String)
        If _grid.CurrentRow Is Nothing Then Return
        Dim expense As Expense = TryCast(_grid.CurrentRow.Tag, Expense)
        If expense Is Nothing Then Return
        If action = "View" Then
            Using details As New frmExpenseEdit(ExpenseFormMode.ViewOnly, expense)
                details.ShowDialog(FindForm())
            End Using
        ElseIf action = "Edit" Then
            Dim copy As New Expense With {
                .ExpenseId = expense.ExpenseId,
                .ExpenseDate = expense.ExpenseDate,
                .Category = expense.Category,
                .Amount = expense.Amount,
                .Description = expense.Description
            }
            Using editor As New frmExpenseEdit(ExpenseFormMode.EditExisting, copy)
                If editor.ShowDialog(FindForm()) = DialogResult.OK Then
                    LoadCategories() : ReloadGrid()
                End If
            End Using
        ElseIf action = "Delete" Then
            DeleteExpense(expense)
        End If
    End Sub

    Private Sub DeleteExpense(expense As Expense)
        Dim question As String =
            "Delete this expense?" & vbCrLf & vbCrLf &
            expense.ExpenseDate.ToString("MMM d, yyyy") & "  |  " & expense.Category & "  |  " &
            UiTheme.FormatMoney(expense.Amount) & vbCrLf & vbCrLf &
            "This cannot be undone."
        If Not UiTheme.Confirm(FindForm(), question) Then Return
        Try
            ExpenseRepository.Delete(expense.ExpenseId)
            LoadCategories()
            ReloadGrid()
        Catch ex As InvalidOperationException
            UiTheme.Notify(FindForm(), ex.Message)
            ReloadGrid()
        Catch ex As Exception
            Debug.WriteLine("EXPENSE DELETE ERROR: " & ex.ToString())
            UiTheme.Notify(FindForm(), "Unable to delete this expense.")
        End Try
    End Sub

    Private Shared Function TextColumn(name As String, header As String, weight As Single, rightAligned As Boolean) As DataGridViewTextBoxColumn
        Dim column As New DataGridViewTextBoxColumn With {
            .Name = name, .HeaderText = header, .ReadOnly = True, .FillWeight = weight
        }
        If rightAligned Then column.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight
        Return column
    End Function



End Class
