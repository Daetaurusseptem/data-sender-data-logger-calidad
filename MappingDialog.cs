using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace DataSender
{
    /// <summary>
    /// Modal dialog for mapping sensor parameter names to file data indices.
    /// </summary>
    public class MappingDialog : Form
    {
        private DataGridView _grid;
        public Dictionary<string, string> Result { get; private set; }

        public MappingDialog(string[] paramNames, Dictionary<string, string> existing)
        {
            Text = "Mapeo de Parámetros";
            Size = new Size(480, 620);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            Font = new Font("Segoe UI", 9f);

            var lbl = new Label
            {
                Text = "Asigne el índice del archivo de datos a cada parámetro:",
                Location = new Point(14, 14),
                Size = new Size(440, 20)
            };
            Controls.Add(lbl);

            _grid = new DataGridView
            {
                Location = new Point(14, 40),
                Size = new Size(436, 480),
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                RowHeadersVisible = false,
                SelectionMode = DataGridViewSelectionMode.CellSelect,
                BackgroundColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
            };

            _grid.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "Parametro",
                HeaderText = "Parámetro",
                ReadOnly = true,
                FillWeight = 55
            });
            _grid.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "Indice",
                HeaderText = "Índice",
                FillWeight = 45
            });

            foreach (var name in paramNames)
            {
                var val = (existing != null && existing.ContainsKey(name))
                    ? existing[name] : "";
                _grid.Rows.Add(name, val);
            }
            Controls.Add(_grid);

            var btnSave = new Button
            {
                Text = "Guardar",
                Location = new Point(250, 535),
                Size = new Size(90, 34),
                BackColor = Color.FromArgb(0, 122, 204),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat
            };
            btnSave.Click += BtnSave_Click;
            Controls.Add(btnSave);

            var btnCancel = new Button
            {
                Text = "Cancelar",
                Location = new Point(350, 535),
                Size = new Size(90, 34),
                FlatStyle = FlatStyle.Flat,
                DialogResult = DialogResult.Cancel
            };
            Controls.Add(btnCancel);

            AcceptButton = btnSave;
            CancelButton = btnCancel;
        }

        private void BtnSave_Click(object sender, EventArgs e)
        {
            Result = new Dictionary<string, string>();
            bool allFilled = true;

            foreach (DataGridViewRow row in _grid.Rows)
            {
                var param = row.Cells["Parametro"].Value?.ToString();
                var index = row.Cells["Indice"].Value?.ToString()?.Trim();
                if (string.IsNullOrEmpty(index))
                {
                    allFilled = false;
                    row.Cells["Indice"].Style.BackColor = Color.MistyRose;
                }
                else
                {
                    Result[param] = index;
                }
            }

            if (!allFilled)
            {
                MessageBox.Show(
                    "Todos los índices deben estar completos.",
                    "Mapeo incompleto",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning
                );
                return;
            }
            DialogResult = DialogResult.OK;
        }
    }

    /// <summary>
    /// Result of a login attempt.
    /// </summary>
    public class LoginResult
    {
        public bool Success { get; set; }
        public string Token { get; set; }
        public string ErrorMessage { get; set; }
    }
}
