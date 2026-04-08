using Newtonsoft.Json;
using Python.Runtime;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Configuration;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using TurnLaminator_Common;
using TurnLaminator_Models;

namespace SDTS_TurnLaminators
{
    public partial class Form1 : Form
    {
        public int status;
        public string MesGetUrl = ConfigurationManager.AppSettings["MesGetUrl"].ToString();
        public string DeviceID = ConfigurationManager.AppSettings["DeviceID"].ToString();
        public Form1()
        {          
            InitializeComponent();
        }     
        private void thunderButton3_Click(object sender, EventArgs e)
        {
            this.Close();
        }
        private void thunderButton4_Click(object sender, EventArgs e)
        {
            try
            {  
                if (string.IsNullOrEmpty(real_txtusers.Text) || string.IsNullOrEmpty((real_txtpsds.Text)))
                {
                    MessageBox.Show("请输入账户名或密码！");
                    return;
                }
                var userdata = HttpService.Get($"{MesGetUrl}rest/users/{real_txtusers.Text}?password={real_txtpsds.Text}", DeviceID, ref status);
                var userInfo = JsonConvert.DeserializeObject<UserInfo>(userdata);
                switch (status)
                {
                    case 200:
                        if (userInfo.roles.Contains("设备管理员"))
                        {
                           
                        }
                        else if (userInfo.roles.Contains("矫治器组长"))
                        {
                          
                        }
                        else if (userInfo.roles.Contains("自动压膜操作员"))
                        {
                           
                        }
                        else if (userInfo.roles.Contains("识别卡"))
                        {
                            
                        }
                        else
                        {                          
                            MessageBox.Show("无操作权限", "提示");
                            return;
                        }

                        var window = new MainForm(userInfo.userName, userInfo.userId);
                        window.Show();
                        this.Hide();
                        break;
                    default:
                        MessageBox.Show($"{userInfo}:{status}", "提示");
                        break;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.ToString());
            }
        }
    }

}
