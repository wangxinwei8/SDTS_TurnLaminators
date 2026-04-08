using AntdUI;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace SDTS_TurnLaminators
{
    public partial class OCRInputForm : Form
    {
        public string ModelOcr;
        Input[] inputgroup;
        public OCRInputForm()
        {
            InitializeComponent();
            inputgroup = new Input[8] { ocr1, ocr2, ocr3, ocr4, ocr5, ocr6, ocr7, ocr8 };
            SubscribeEvents();
        }

        private void OCRInputForm_Load(object sender, EventArgs e)
        {

        }
        private void SubscribeEvents()
        {
            List<Control> inputs = new List<Control> { ocr1, ocr2, ocr3, ocr4, ocr5, ocr6, ocr7, ocr8 };
            foreach (var button in inputs)
            {
                button.TextChanged += ocr_TextChanged;
            }
        }
        private void button2_Click(object sender, EventArgs e)
        {
            ocr1.Text = string.Empty;
            ocr2.Text = string.Empty;
            ocr3.Text = string.Empty;
            ocr4.Text = string.Empty;
            ocr5.Text = string.Empty;
            ocr6.Text = string.Empty;
            ocr7.Text = string.Empty;
            ocr8.Text = string.Empty;
            this.Close();
        }

        private void button1_Click(object sender, EventArgs e)
        {
            ModelOcr = "";
            foreach (var strSPlit in inputgroup)
            {
                ModelOcr += strSPlit.Text;
            }
            ocr1.Text = string.Empty;
            ocr2.Text = string.Empty;
            ocr3.Text = string.Empty;
            ocr4.Text = string.Empty;
            ocr5.Text = string.Empty;
            ocr6.Text = string.Empty;
            ocr7.Text = string.Empty;
            ocr8.Text = string.Empty;
            this.Close();
        }
        private void ocr_TextChanged(object sender, EventArgs e)
        {
            Input input = (Input)sender;
            int tbx_Index = inputgroup.ToList().IndexOf(input);
            //跳转下个textbox
            if (tbx_Index < 7 && !string.IsNullOrEmpty(input.Text))
            {
                if (string.IsNullOrEmpty(inputgroup[tbx_Index + 1].Text))
                {
                    inputgroup[tbx_Index + 1].Focus();
                }
            }
        }
    }
}
