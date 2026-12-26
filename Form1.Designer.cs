namespace SecretSanta.Desktop;

partial class Form1
{
    /// <summary>
    ///  Required designer variable.
    /// </summary>
    private System.ComponentModel.IContainer components = null;

    /// <summary>
    ///  Clean up any resources being used.
    /// </summary>
    /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
    protected override void Dispose(bool disposing)
    {
        if (disposing && (components != null))
        {
            components.Dispose();
        }
        base.Dispose(disposing);
    }

    #region Windows Form Designer generated code

    /// <summary>
    ///  Required method for Designer support - do not modify
    ///  the contents of this method with the code editor.
    /// </summary>
    private void InitializeComponent()
    {
        components = new System.ComponentModel.Container();
        AutoScaleMode = AutoScaleMode.Font;
        ClientSize = new Size(800, 450);
        MinimumSize = new Size(816, 489);
        Text = "Secret Santa";

        participantsGrid = new ParticipantGrid {
            Location = new Point(12, 12),
            Size = new Size(776, 300),
            Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToResizeColumns = true,
            AutoGenerateColumns = false,
            MultiSelect = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect
        };
        participantsGrid.Columns.AddRange(
            new DataGridViewCheckBoxColumn {
                Name = "Active",
                DataPropertyName = "IsActive",
                HeaderText = "Active",
                SortMode = DataGridViewColumnSortMode.Programmatic,
                Width = 75
            },
            new DataGridViewTextBoxColumn {
                Name = "FullName",
                DataPropertyName = "FullName",
                HeaderText = "Full name",
                ReadOnly = true,
                SortMode = DataGridViewColumnSortMode.Programmatic,
                Width = 400
            },
            new DataGridViewTextBoxColumn {
                Name = "Email",
                DataPropertyName = "Email",
                HeaderText = "Email",
                ReadOnly = true,
                SortMode = DataGridViewColumnSortMode.Programmatic,
                Width = 230
            });

        fullNameLabel = new Label {
            Text = "Full name:",
            Location = new Point(12, 325),
            Size = new Size(65, 23),
            Anchor = AnchorStyles.Bottom | AnchorStyles.Left
        };
        fullNameTextBox = new TextBox {
            Location = new Point(83, 322),
            Size = new Size(220, 23),
            Anchor = AnchorStyles.Bottom | AnchorStyles.Left
        };
        emailLabel = new Label {
            Text = "Email:",
            Location = new Point(320, 325),
            Size = new Size(45, 23),
            Anchor = AnchorStyles.Bottom | AnchorStyles.Left
        };
        emailTextBox = new TextBox {
            Location = new Point(365, 322),
            Size = new Size(220, 23),
            Anchor = AnchorStyles.Bottom | AnchorStyles.Left
        };
        participantActionButton = new Button {
            Text = "Add participant",
            Location = new Point(600, 321),
            Size = new Size(176, 27),
            Anchor = AnchorStyles.Bottom | AnchorStyles.Right
        };
        newParticipantButton = new Button {
            Text = "New participant",
            Location = new Point(600, 354),
            Size = new Size(105, 27),
            Anchor = AnchorStyles.Bottom | AnchorStyles.Right
        };
        deleteButton = new Button {
            Text = "Delete",
            Location = new Point(711, 354),
            Size = new Size(65, 27),
            Anchor = AnchorStyles.Bottom | AnchorStyles.Right
        };
        eventsButton = new Button {
            Text = "Next: Events",
            Location = new Point(494, 390),
            Size = new Size(176, 38),
            Anchor = AnchorStyles.Bottom | AnchorStyles.Right,
            BackColor = SystemColors.Highlight,
            ForeColor = SystemColors.HighlightText,
            Font = new Font(Font, FontStyle.Bold),
            FlatStyle = FlatStyle.Flat,
            UseVisualStyleBackColor = false
        };
        settingsButton = new Button {
            Text = "Settings",
            Location = new Point(676, 390),
            Size = new Size(100, 38),
            Anchor = AnchorStyles.Bottom | AnchorStyles.Right,
            BackColor = SystemColors.Control,
            ForeColor = SystemColors.ControlText,
            Font = new Font(Font, FontStyle.Bold),
            FlatStyle = FlatStyle.Flat,
            UseVisualStyleBackColor = false
        };
        retryButton = new Button {
            Text = "Retry loading",
            Location = new Point(12, 350),
            Size = new Size(110, 27),
            Anchor = AnchorStyles.Bottom | AnchorStyles.Left,
            Visible = false
        };
        statusLabel = new Label {
            Location = new Point(12, 388),
            Size = new Size(464, 40),
            Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right
        };

        Controls.AddRange(new Control[] {
            participantsGrid,
            fullNameLabel,
            fullNameTextBox,
            emailLabel,
            emailTextBox,
            participantActionButton,
            newParticipantButton,
            deleteButton,
            eventsButton,
            settingsButton,
            retryButton,
            statusLabel
        });
    }

    private ParticipantGrid participantsGrid;
    private Label fullNameLabel;
    private TextBox fullNameTextBox;
    private Label emailLabel;
    private TextBox emailTextBox;
    private Button participantActionButton;
    private Button newParticipantButton;
    private Button deleteButton;
    private Button eventsButton;
    private Button settingsButton;
    private Button retryButton;
    private Label statusLabel;

    #endregion
}
