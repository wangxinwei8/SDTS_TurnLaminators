using AntdUI;
using AntdUI.Svg;
using EasyModbus;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Python.Runtime;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Configuration;
using System.Data;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Security.Policy;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Xml.Linq;
using TurnLaminator_BLLs;
using TurnLaminator_Common;
using TurnLaminator_Models;
using static TurnLaminator_Models.ModelGroup;

namespace SDTS_TurnLaminators
{
    public partial class MainForm : Form
    {
        private object obj = new object();//创建一个锁对象
        OCRInputForm ocrform = new OCRInputForm();
        LoadingForm loadingForm = new LoadingForm();
        public bool warmup = true;
        /// <summary>
        /// POST丢失数据
        /// </summary>
        private readonly List<PostLostInfo> PostLost = new List<PostLostInfo>();
        //数据库相关参数
        private sdts_bll _bll = new sdts_bll();
        //扫码枪相关参数
        private string ScannerCom;
        SerialTool ScannerTool;
        public string Material_lot = "";  //卷材编号
        //相机相关参数
        Bitmap grabimg2 = null;
        private IVision CCD;   //相机       
        public string CCDIP = ConfigurationManager.AppSettings["CCDIP"].ToString();
        public double ExposureTime = Convert.ToDouble(ConfigurationManager.AppSettings["ExposureTime"]);
        //设备相关参数
        public string MESHeader = ConfigurationManager.AppSettings["MesGetUrl"].ToString();
        public string DeviceID = ConfigurationManager.AppSettings["DeviceID"].ToString();
        public string ProductionLine = ConfigurationManager.AppSettings["ProductionLine"].ToString();
        /// <summary>
        /// 当前矫治器
        /// </summary>
        public string alignerid = "";
        /// <summary>
        /// 当前用户
        /// </summary>
        public string username = "";
        /// <summary>
        /// 当前用户ID
        /// </summary>
        public string userid = "";
        /// <summary>
        /// 卷材厚度
        /// </summary>
        public string Materialthickness = "";
        /// <summary>
        /// 卷材大类型
        /// </summary>
        public string Material = "";
        /// <summary>
        /// 卷材子类类型
        /// </summary>
        public string MaterialSubType = "";
        public string UpModelId;
        public SlotModelInfo UpReadModel = new SlotModelInfo();    //相机识别ID
        static SlotModelInfo PreClampModel;
        public string imagePath = ConfigurationManager.AppSettings["imagePath"].ToString();
        public string NGPath = ConfigurationManager.AppSettings["NGPath"].ToString();
        public bool isreadok = false;
        /// <summary>
        /// 当前选中配
        /// </summary>
        public FormulasData SelectedHeatingFormula;
        //PLC相关参数
        ModbusClient client = new ModbusClient();
        public string PLCIP = ConfigurationManager.AppSettings["PLCIP"].ToString();
        public int PLCPort = Convert.ToInt32(ConfigurationManager.AppSettings["PLCPort"]);
        public MainForm()
        {
            InitializeComponent();
        }
        public MainForm(string _username, string _userid)
        {
            InitializeComponent();
            this.username = _username;
            this.userid = _userid;
            //loadingForm.Show();
        }

        private void MainForm_Load(object sender, EventArgs e)
        {
            try
            {
                //python初始化
                PythonInit();
                //数据库初始化
                if (_bll.getConnection() != null)
                {
                    iconsql.State = AntdUI.TType.Success;
                    LogWrite("数据库连接成功...");
                }
                else
                {
                    LogWrite("数据库连接失败...");
                    iconsql.State = AntdUI.TType.Error;
                    // IsStartAll = false;
                }
                //扫码枪初始化
                ScannerCom = ConfigurationManager.AppSettings["ScannerCom"].ToString();
                ScannerTool = new SerialTool(ScannerCom, 115200);
                var ret = ScannerTool.IsOpen();
                if (ret)
                {
                    LogWrite("扫码枪连接成功");
                    iconscanner.State = AntdUI.TType.Success;
                    ScannerTool.EventCardMes += SerialTool_EventCardMes;
                }
                else
                {
                    LogWrite("扫码枪连接失败");
                    iconscanner.State = AntdUI.TType.Error;
                }
                //相机初始化
                CCD = new PylonControl();
                CCD.Init(CCDIP, ExposureTime);
                // grabimginit = CCD.Grab();
                //grabimginit.RotateFlip(RotateFlipType.Rotate90FlipNone);
                picture1.Image = CCD.Grab();
                CCD.Dispose();
                iconcamera.State = AntdUI.TType.Success;
                LogWrite("相机连接成功...");
                //PLC初始化
                client.Connect(PLCIP, PLCPort);
                if (client.Connected)
                {
                    LogWrite("PLC连接成功...");
                    iconplc.State = AntdUI.TType.Success;
                }
                else
                {
                    LogWrite("PLC连接失败...");
                    iconplc.State = AntdUI.TType.Error;
                }
                loadingForm.Close();
                timer1.Interval = 4500;   //定时器
                timer1.Start();
                Task.Run(() => { CommonHelper.DeleteFile(NGPath, 7); });
            }
            catch (Exception ex)
            {
                loadingForm.Close();
                LogWrite(ex.ToString());
            }

        }

        public void LogWrite(string msg)
        {
            this.BeginInvoke(new Action(() =>
            {
                int lines = txtlog.GetLineFromCharIndex(txtlog.TextLength) + 1; //限制行数
                if (lines > 50)
                {
                    txtlog.Clear();
                }
                txtlog.AppendText(DateTime.Now + ":" + msg + "\r\n");
                Task.Factory.StartNew(() =>
                {
                    LogMethod(msg);
                });
            }
            ));
        }

        private async Task LogMethod(string sr)
        {
            try
            {
                lock (obj)
                {
                    string dd = DateTime.Now.ToString("dd");
                    if (DateTime.Now.ToString("dd") == "30")
                    {
                        foreach (string filePath in Directory.GetFiles(@"log"))
                        {
                            FileInfo fileInfo = new FileInfo(filePath);
                            TimeSpan t = DateTime.Now - fileInfo.CreationTime;  //当前时间  减去 文件创建时间                       
                            if (t.Days > 25)   //保存的时间 ；  单位：天
                            {
                                System.IO.File.Delete(filePath);
                            }
                        }
                    }
                    string logpath = "log\\loginfo" + DateTime.Now.Year.ToString() + DateTime.Now.Month.ToString() + DateTime.Now.Day;
                    using (StreamWriter sw = new StreamWriter(logpath, true))
                    {
                        sw.WriteLine(DateTime.Now.ToString() + ":" + sr + Environment.NewLine);
                        sw.Close();
                    }
                }
            }
            catch { }
        }

        private void SerialTool_EventCardMes(string msg)
        {
            LogWrite($"读取到扫码枪消息：{msg}");
            Material_lot = msg;
            Task.Run(async () => { await ChangeLot(Material_lot); });
        }

        private async Task ChangeLot(string lotid)
        {
            try
            {
                ocrform.Visible = false;
                //获取卷材信息
                var sublotresult = await HttpService.GetAsync($"{MESHeader}rest/sublots/{lotid}").ConfigureAwait(false);
                if (sublotresult.Item2 == 200)
                {
                    Material_lot = lotid;
                    SublotsData sublots = JsonConvert.DeserializeObject<SublotsData>(sublotresult.Item1);
                    Dictionary<string, string> caseDic = new Dictionary<string, string>();
                    foreach (var keypara in sublots.description)
                    {
                        try
                        {
                            if (!string.IsNullOrEmpty(keypara.value))
                            {
                                caseDic.Add(keypara.key, keypara.value);
                            }
                        }
                        catch (Exception)
                        {
                        }
                    }
                    Materialthickness = caseDic["thickness"];
                    Material = caseDic["filmType"];
                    //卷材子类型=filmType+subType（如filmType=MC,subType=1,Material=MC1）
                    MaterialSubType = caseDic["subType"];
                }
                else
                {
                    Material_lot = "";
                    //ChangeMaterialOK = false;
                    LogWrite($"{lotid},切换卷材时，获取卷材信息失败！{sublotresult.Item2}:{sublotresult.Item1}");
                    MessageBox.Show($"{lotid},切换卷材时，获取卷材信息失败！{sublotresult.Item2}:{sublotresult.Item1}");
                    //添加PLC报警，暂停运行              
                    return;
                }
                //获取光固化信息                          
                ocrform.ShowDialog();
                UpModelId = ocrform.ModelOcr;
                LogWrite($"人工输入:{UpModelId}");
                if (string.IsNullOrEmpty(UpModelId) || UpModelId.Length < 8)
                {
                    LogWrite($"切换卷材失败，请输入光固化ID");
                    MessageBox.Show($"切换卷材失败，请输入光固化ID");
                    return;
                }
                var iswanbao = false;
                var mesResult = await HttpService.GetModelInfo(UpModelId, MESHeader, DeviceID);
                if (mesResult.Item2 == 200)
                {
                    ModelData model_data = JsonConvert.DeserializeObject<ModelData>(mesResult.Item1);
                    if (!model_data.remade && (model_data.order.products.Contains("完成保持器") || model_data.order.products.Contains("外加工保持器") || (model_data.order.products.Contains("中期保持器") && model_data.alignerSpec.material == "MC")))
                    {
                        iswanbao = true;
                    }
                    //校验光固化输入是否符合卷材类型
                    if (Material != model_data.alignerSpec.material)
                    {
                        LogWrite($"切换卷材失败,{UpModelId}应用{model_data.alignerSpec.material}-{model_data.alignerSpec.thickness}卷材");
                        LogWrite($"{lotid}卷材为{Material}{MaterialSubType}-{Materialthickness}类型卷材");
                        //ChangeMaterialOK = false;
                        //添加PLC报警，暂停运行
                        //PlcModbus.WriteIndexBool(byte0Address, (int)byte0.手动暂停, 1);
                        return;
                    }
                    if (Materialthickness != model_data.alignerSpec.thickness)
                    {
                        LogWrite($"切换卷材失败,{UpModelId}应用{model_data.alignerSpec.material}-{model_data.alignerSpec.thickness}卷材");
                        LogWrite($"{lotid}卷材为{Material}{MaterialSubType}-{Materialthickness}类型卷材");
                        // ChangeMaterialOK = false;
                        //添加PLC报警，暂停运行
                        //PlcModbus.WriteIndexBool(byte0Address, (int)byte0.手动暂停, 1);
                        return;
                    }
                }
                else
                {
                    LogWrite($"光固化:{UpModelId}获取信息失败:{mesResult.Item1},代码{mesResult.Item2}");
                    //ChangeMaterialOK = false;
                    //添加PLC报警，暂停运行
                    // PlcModbus.WriteIndexBool(byte0Address, (int)byte0.手动暂停, 1);
                    return;
                }

                if (iswanbao)
                {
                    LogWrite($"光固化:{UpModelId}为完保配方，无法压膜");
                    return;
                }
                else
                {
                    var formulalists = _bll.GetAllQuery();
                    if (formulalists.Count == 0)
                    {
                        LogWrite("配方获取为空");
                        return;
                    }
                    else
                    {
                        SelectedHeatingFormula = formulalists.Where(p => p.Materialthickness == Materialthickness && p.Material == Material).FirstOrDefault();
                    }
                }
                if (SelectedHeatingFormula == null)
                {
                    MessageBox.Show($"人工切换卷材失败，原因:未找到对应配方，卷材批次{lotid}");
                    Material_lot = "";
                    Material = "";
                    Materialthickness = "";
                    return;
                }
                lblformula.Text = SelectedHeatingFormula.Material + "-" + SelectedHeatingFormula.Materialthickness;
                lblpulltime1.Text = SelectedHeatingFormula.PullTime.ToString();
                lblpulltime2.Text = SelectedHeatingFormula.PullTime2.ToString();
                lblpressuretime.Text = SelectedHeatingFormula.PressureTime.ToString();
                //lblpressurevalue.Text= SelectedHeatingFormula.PressureValue.ToString();
                lbllot.Text = lotid;
                OperationRecordModel operationRecordModel = new OperationRecordModel();
                operationRecordModel.creationTime = DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss.fffzzz");
                operationRecordModel.userId = userid;
                operationRecordModel.deviceId = DeviceID;
                operationRecordModel.operation = "switchFormula";
                operationRecordModel.description = new OperationRecordDescription() { packageId = lotid, formulaId = SelectedHeatingFormula.FormulaId };

                string lotvalue = JsonConvert.SerializeObject(operationRecordModel);
                LogWrite("切换卷材json：" + lotvalue);
                var changeresult = await HttpService.PostAsync($"{MESHeader}rest/operationRecords", lotvalue).ConfigureAwait(false);
                if (changeresult.Item2 == 204)
                {
                    client.WriteSingleRegister(100, Convert.ToInt16(SelectedHeatingFormula.PressureTime));
                    client.WriteSingleRegister(102, Convert.ToInt16(SelectedHeatingFormula.PressureTime));
                    client.WriteSingleRegister(104, Convert.ToInt16(SelectedHeatingFormula.PullTime));
                    client.WriteSingleRegister(106, Convert.ToInt16(SelectedHeatingFormula.PullTime2));
                    client.WriteSingleRegister(200, Convert.ToInt16(SelectedHeatingFormula.AreaTemp1));
                    client.WriteSingleRegister(201, Convert.ToInt16(SelectedHeatingFormula.AreaTemp2));
                    if (SelectedHeatingFormula.Isblowing == 1)
                    {
                        client.WriteSingleCoil(202, true);
                    }
                    else
                    {
                        client.WriteSingleCoil(202, false);
                    }
                    LogWrite($"人工切换卷材成功，卷材批次{lotid},厚度{Materialthickness}");
                }
                else
                {
                    LogWrite($"人工切换卷材失败，原因:{changeresult.Item1}，卷材批次{lotid}");
                    //添加PLC报警，暂停运行
                    client.WriteSingleCoil(201, true); //暂停信号
                    Material_lot = "";
                    Material = "";
                    Materialthickness = "";
                }
            }
            catch (Exception ex)
            {
                LogWrite($"人工切换卷材批次{lotid}失败，原因:{ex.Message}");
                //添加PLC报警，暂停运行
                Material_lot = "";
                Material = "";
                Materialthickness = "";
            }
        }

        private void PythonInit()
        {
            try
            {
                var pathToVirtualEnv = "D:\\d2l\\";
                Runtime.PythonDLL = System.IO.Path.Combine(pathToVirtualEnv, "python39.dll");
                PythonEngine.PythonHome = System.IO.Path.Combine(pathToVirtualEnv, "python.exe");
                PythonEngine.PythonPath = $"{pathToVirtualEnv}\\Lib\\site-packages;{pathToVirtualEnv}\\Lib;{pathToVirtualEnv}\\DLLs";
                LogWrite("python初始化成功...");
                PythonEngine.Initialize();
            }
            catch (Exception e)
            {
                LogWrite("Python环境初始化失败：" + e.Message);
            }
        }

        private void button1_Click(object sender, EventArgs e)
        {
            string imagepaths = @"C:\Users\zhouzhenxing\Desktop\Debug\imagepath\ocrbmp.bmp";
            var asd = PythonEngine.BeginAllowThreads();
            try
            {
                using (Py.GIL())
                {
                    dynamic pyProg = Py.Import("cut_ocr_v3");
                    var result = pyProg.pd_ocr(imagePath);
                    var str = (string)result;
                    MessageBox.Show(str);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.ToString());
            }
            finally
            {
                PythonEngine.EndAllowThreads(asd);
            }
        }

        private void lblfilmnum_Click(object sender, EventArgs e)
        {

        }

        private void timer1_Tick(object sender, EventArgs e)
        {
            try
            {
                float _pressurenow = client.ReadHoldingRegisters(Convert.ToInt16(600), 1)[0];
                lblpressurenow.Text = (_pressurenow / 1000).ToString();
                //上料识别
                if (client.ReadCoils(101, 1)[0])
                {
                    client.WriteSingleCoil(101, false);
                    client.WriteSingleCoil(203, true);
                    LogWrite("收到拍照信号");
                    //Task.Run(UpRead).ConfigureAwait(false);
                    UpRead();
                }
                //合模信号
                if (client.ReadCoils(100, 1)[0])
                {
                    client.WriteSingleCoil(100, false);
                    lblfilmnum.Text = (Convert.ToInt32(lblfilmnum.Text) + 1).ToString();
                    LogWrite("收到合模信号");
                }
            }
            catch (Exception ex)
            {

            }
            Thread.Sleep(20);
        }

        private async void UpRead()
        {
            string value2 = "";
            try
            {
                CCD = new PylonControl();
                CCD.Init(CCDIP, ExposureTime);
                Bitmap grabimg = null;
                //判断是否扫卷材
                //if (string.IsNullOrEmpty(Material_lot))
                //{
                //    LogWrite("无卷材信息,请扫码后作业!");
                //    return;
                //}
                for (int i = 0; i < 3; i++)
                {
                    try
                    {
                        grabimg = CCD.Grab();
                        picture1.Image = grabimg;
                        grabimg2 = grabimg;
                        Thread.Sleep(100);
                        grabimg.Save(imagePath);
                        break;
                    }
                    catch (Exception)
                    {
                        CCD.Dispose();
                        Thread.Sleep(1000);
                        CCD.Init(CCDIP, ExposureTime);
                    }
                    if (i == 2)
                    {
                        LogWrite("相机拍照异常，连续三次拍照失败。");
                        client.WriteSingleCoil(200, true);        //拍照完成信号
                        return;
                    }
                }
                //拍照成功
                CCD.Dispose();
                UpModelId = PythonOCR(imagePath);
                if (string.IsNullOrEmpty(UpModelId))
                {
                    LogWrite("上料工位相机识别失败,光固化ID校验失败,ID号为：" + UpModelId + "。。。");
                    UpModelId = "NoRead";
                    UpReadModel.modelId = "NoRead";
                    UpReadModel.modelState = ModelState.无信息;
                }
                UpModelId = UpModelId.Replace('O', '0');
                if (UpModelId.Length >= 8)
                {
                    UpModelId = UpModelId.Substring(0, 8);
                }
                if (UpModelId != null)
                {
                    UpReadModel.modelId = UpModelId;
                }
                if (UpModelId != null && UpModelId != "NoRead" && UpModelId.Length == 8)
                {
                    LogWrite("上料工位相机识别成功,识别结果为：" + UpReadModel.modelId + "。。。");
                    var models = new ModelGroup
                    {
                        lotid = Material_lot,
                        Slots = new ModelGroup.SlotModelInfo[] { new ModelGroup.SlotModelInfo() { slotIndex = 0, modelId = UpReadModel.modelId, modelState = ModelGroup.ModelState.无信息, ReadBitmap = grabimg } }
                    };
                    var mesResult = await CheckModelId(models, MESHeader, Material_lot, ProductionLine, SelectedHeatingFormula.Materialthickness, SelectedHeatingFormula.Material, SelectedHeatingFormula.ResinType, SelectedHeatingFormula.FormulaName);
                    UpReadModel.modelState = models.Slots[0].modelState;
                    switch (mesResult.Item2)
                    {
                        case 0:

                            isreadok = true;
                            LogWrite($"光固化ID{UpReadModel.modelId}信息校验成功");
                            break;
                        case 1:
                            LogWrite(mesResult.Item1);
                            isreadok = false;
                            LogWrite($"光固化ID{UpReadModel.modelId},校验信息不匹配");
                            // PlcModbus.WriteIndexBool(byte0Address, (int)byte0.上料工位拍照ng, 1);
                            break;
                        default:
                            break;
                    }
                }
                else
                {
                    // PlcModbus.WriteIndexBool(byte0Address, (int)byte0.上料工位拍照完成, 1);
                    LogWrite("上料工位相机识别失败,光固化ID校验失败,ID号为：" + UpModelId + "。。。");
                    isreadok = false;
                    UpReadModel.modelId = "NoRead";
                    var floderPath2 = NGPath + @"\" + DateTime.Now.ToString("yyyyMMddhhmmss") + $"-{UpModelId}";
                    //保存识别失败数据
                    if (!Directory.Exists(floderPath2))
                    {
                        Directory.CreateDirectory(floderPath2);
                    }
                    LogWrite($"光固化{UpModelId}未上传数据，已保存至{floderPath2}");
                    using (var sw = new StreamWriter($"{floderPath2}\\{UpModelId}.json", false))
                    {
                        value2 = Returnvalue();
                        var json = JsonConvert.SerializeObject(value2);
                        sw.Write(json);
                    }
                    SaveImage(grabimg, UpModelId, NGPath);
                    // SaveImage(grabimg, DateTime.Now.ToString("yyyyMMddhhmmss") + $"-{UpModelId}", DataPathcs.GetConnectionStringsConfig("UpImageFailPath") + @"\" + DateTime.Now.ToString("yyyyMMdd"));
                    UpReadModel.modelState = ModelState.无信息;
                }
            }

            catch (Exception ex)
            {
                LogWrite("上料信号处理异常：" + ex.Message);
            }
            finally
            {
                if (isreadok)
                {
                    await Task.Run(() =>
                    {
                        ClampingAsync();

                    });
                }
                client.WriteSingleCoil(200, true);        //拍照完成信号
                LogWrite("发送拍照完成信号");
            }
        }
        public string Returnvalue()
        {
            SlotModelInfo ClampModel = new SlotModelInfo();

            ModelGroup modelGroup = new ModelGroup();
            modelGroup.Slots = new ModelGroup.SlotModelInfo[] { ClampModel };
            string value1 = "";

            ClampModel.modelId = UpModelId;
            ClampModel.pressureTime = (((float)SelectedHeatingFormula.PressureTime)).ToString();
            ClampModel.pressureValue = SelectedHeatingFormula.PressureValue.ToString();
            ClampModel.pullTime = (((float)SelectedHeatingFormula.PullTime)).ToString();
            ClampModel.pullTime2 = (((float)SelectedHeatingFormula.PullTime2)).ToString();


            string localtime = DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss.fffzzz");
            ProductOperator rootobject2 = new ProductOperator
            {
                userId = userid,
                deviceId = DeviceID,
                productionType = "thermoformming",
                creationTime = localtime,
            };
            rootobject2.description = new Discriptin[7];
            rootobject2.description[0] = new Discriptin
            {
                key = "duration",
                value = modelGroup.Slots[0].pullTime
            };

            rootobject2.description[1] = new Discriptin
            {
                key = "packageId",
                value = Material_lot
            };
            rootobject2.description[2] = new Discriptin
            {
                key = "retry",
                value = "FALSE"
            };
            rootobject2.description[3] = new Discriptin
            {
                key = "modelId",
                value = modelGroup.Slots[0].modelId
            };
            rootobject2.description[4] = new Discriptin
            {
                key = "pressureValue",
                value = modelGroup.Slots[0].pressureValue
            };
            rootobject2.description[5] = new Discriptin
            {
                key = "pressureTime",
                value = modelGroup.Slots[0].pressureTime
            };
            rootobject2.description[6] = new Discriptin
            {
                key = "pullTime",
                value = (Convert.ToInt32(modelGroup.Slots[0].pullTime) + Convert.ToInt32(modelGroup.Slots[0].pullTime2)).ToString()
            };
            value1 = JsonConvert.SerializeObject(rootobject2);
            return value1;
        }
        public void SaveImage(Bitmap image, string result, string savepath)
        {
            var name = result.Replace("*", "_");
            //name+="-"+DateTime.Now.Minute+"-"+DateTime.Now.Second;
            //var floderPath = savepath+DateTime.Now.Month+"-"+DateTime.Now .Day;
            var floderPath = savepath + @"\" + DateTime.Now.ToString("yyyyMMddhhmmss") + $"-{name}";
            if (!Directory.Exists(floderPath))
            {
                Directory.CreateDirectory(floderPath);
            }
            var imagepath = $"{floderPath}/{name}.jpg";
            ImageHelper.getThumImage(image, 100, 1, imagepath);
        }
        private string PythonOCR(string imagepaths)
        {
            LogWrite("开始识别字符");
            var asd = PythonEngine.BeginAllowThreads();
            try
            {
                using (Py.GIL())
                {
                    dynamic pyProg = Py.Import("cut_ocr_v3");
                    if (warmup)
                    {
                        pyProg.warmup_ocr();
                        warmup = false;
                    }
                    var result = pyProg.pd_ocr(imagepaths);
                    var str = (string)result;
                    return str;
                }
            }
            catch (Exception ex)
            {
                LogWrite(ex.ToString());
                return "error";
            }
            finally
            {
                PythonEngine.EndAllowThreads(asd);
            }
        }

        private async Task ClampingAsync()
        {
            try
            {
                isreadok = false;
                string clampId = "";
                string value3 = "";
                SlotModelInfo ClampModel = new SlotModelInfo();
                //更新矫治器状态，已压膜
                if (true)
                {
                    var modelInfo = new ModelInfo();
                    var Pre = PreClampModel;
                    PreClampModel = new SlotModelInfo() { modelId = "NoRead" };
                    //if (Pre != null)
                    //{
                    //ClampingOCR = Pre.modelId;
                    //clampId = ClampingOCR;
                    //FormSitelist[0].ModelId = clampId;
                    try
                    {
                        ClampModel.modelId = UpModelId;
                        ClampModel.pressureTime = (((float)SelectedHeatingFormula.PressureTime)).ToString();
                        ClampModel.pressureValue = SelectedHeatingFormula.PressureValue.ToString();
                        ClampModel.pullTime = (((float)SelectedHeatingFormula.PullTime)).ToString();
                        ClampModel.pullTime2 = (((float)SelectedHeatingFormula.PullTime2)).ToString();
                    }
                    catch (Exception ex)
                    {
                        LogWrite($"{UpModelId}转换出错，原因：" + ex.ToString());
                    }

                    //}
                    //}
                    //else
                    //{
                    //    UpModelId = "NoRead";
                    //    ClampModel.modelState = Pre.modelState;
                    //}

                    LogWrite(ClampModel.modelId + ",开始上传mes合模信息。。。");
                    ModelGroup modelGroup = new ModelGroup();
                    modelGroup.Slots = new ModelGroup.SlotModelInfo[] { ClampModel };
                    //手工压膜记录校验
                    var url = $"{MESHeader}rest/productionRecords?modelId={"c1CJL"}&productionType=manualThermoformming";
                    var IsNeedToThermoforming =await HttpService.GetAsync(url).ConfigureAwait(false);
                    var IsThermoformming = JsonConvert.DeserializeObject<IsThermoformming[]>(IsNeedToThermoforming.Item1);
                    if (IsThermoformming.Length > 0)
                    {
                        LogWrite("已经存在手工压膜记录，无法上传");
                        MessageBox.Show("已经存在手工压膜记录，无法上传");
                    }
                    var mesResult = await FormUpdateToMes(modelGroup, Material_lot, MESHeader);
                    var floderPath2 = NGPath + @"\" + DateTime.Now.ToString("yyyyMMddhhmmss") + $"-{UpModelId}";
                    if (mesResult.Contains("上传数据失败"))
                    {
                        //保存识别失败数据
                        if (!Directory.Exists(floderPath2))
                        {
                            Directory.CreateDirectory(floderPath2);
                        }
                        LogWrite($"光固化{UpModelId}未上传数据，已保存至{floderPath2}");
                        using (var sw = new StreamWriter($"{floderPath2}\\{UpModelId}.json", false))
                        {
                            value3 = Returnvalue();
                            var json = JsonConvert.SerializeObject(value3);
                            sw.Write(json);
                        }
                        SaveImage(grabimg2, UpModelId, NGPath);
                    }
                    LogWrite(mesResult);
                }
                else
                {

                }

                Thread.Sleep(1500);
            }
            catch (Exception ex)
            {
                LogWrite("记录上传过程中发生报错" + ex.ToString());
            }
        }

        public async Task<string> FormUpdateToMes(ModelGroup modelGroup, string Material_lot, string Url)
        {

            string message = $"光固化{modelGroup.Slots[0].modelId}状态不明，未上传数据";
            try
            {
                string value1 = "";
                string localtime = DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss.fffzzz");
                ProductOperator rootobject2 = new ProductOperator
                {
                    userId = userid,
                    deviceId = DeviceID,
                    productionType = "thermoformming",
                    creationTime = localtime,
                };
                rootobject2.description = new Discriptin[7];
                rootobject2.description[0] = new Discriptin
                {
                    key = "duration",
                    value = modelGroup.Slots[0].pullTime
                };

                rootobject2.description[1] = new Discriptin
                {
                    key = "packageId",
                    value = Material_lot
                };
                rootobject2.description[2] = new Discriptin
                {
                    key = "retry",
                    value = "FALSE"
                };
                rootobject2.description[3] = new Discriptin
                {
                    key = "modelId",
                    value = modelGroup.Slots[0].modelId
                };
                rootobject2.description[4] = new Discriptin
                {
                    key = "pressureValue",
                    value = modelGroup.Slots[0].pressureValue
                };
                rootobject2.description[5] = new Discriptin
                {
                    key = "pressureTime",
                    value = modelGroup.Slots[0].pressureTime
                };
                rootobject2.description[6] = new Discriptin
                {
                    key = "pullTime",
                    value = (Convert.ToInt32(modelGroup.Slots[0].pullTime) + Convert.ToInt32(modelGroup.Slots[0].pullTime2)).ToString()
                };
                value1 = JsonConvert.SerializeObject(rootobject2);
                LogWrite("上传json：" + value1);
                switch (modelGroup.Slots[0].modelState)
                {
                    case ModelGroup.ModelState.OK:
                        var postresult = await HttpService.PostAsync($"{Url}rest/productionRecords", value1);
                        if (postresult.Item2 == 201)
                        {
                            message = $"光固化{modelGroup.Slots[0].modelId}上传数据成功";
                            //if (PostLost.Count > 0 && !retryLock) PostRetry();
                        }
                        else
                        {
                            message = $"光固化{modelGroup.Slots[0].modelId},上传数据失败:{postresult.Item2},{postresult.Item1}";
                            if (postresult.Item2 == 400)
                            {
                                var name1 = modelGroup.Slots[0].modelId.Replace("*", "_");
                                //var floderPath = $"{DataPathcs.GetConnectionStringsConfig("Imagepath")}{name}";
                                var floderPath1 = modelGroup.Slots[0].floderPath;
                                if (!Directory.Exists(floderPath1))
                                {
                                    Directory.CreateDirectory(floderPath1);
                                }
                                LogWrite($"光固化{modelGroup.Slots[0].modelId}未上传数据，已保存至{floderPath1}");
                                using (var sw = new StreamWriter($"{floderPath1}\\{name1}.json", false))
                                {
                                    var json = JsonConvert.SerializeObject(value1);
                                    sw.Write(json);
                                }
                                // SaveImage(modelGroup.Slots[0].ReadBitmap, modelGroup.Slots[0].modelId, modelGroup.Slots[0].floderPath);
                                message = $"光固化{modelGroup.Slots[0].modelId}未请求到信息，未上传数据";
                            }
                            else
                            {
                                var lostinfo = new PostLostInfo()
                                {
                                    modelid = modelGroup.Slots[0].modelId,
                                    localTime = localtime,
                                    retrytime = 0,
                                    RetryType = 1,
                                    packageId = Material_lot,
                                    averageTemperature = modelGroup.Slots[0].averageTemperature,
                                    pressureValue = modelGroup.Slots[0].pressureValue,
                                    pressureTime = modelGroup.Slots[0].pressureTime,
                                    pullLength = modelGroup.Slots[0].pullLength,
                                    pullTime = modelGroup.Slots[0].pullTime,

                                };
                                PostLost.Add(lostinfo);
                                using (StreamWriter sw = new StreamWriter("PostLost.json"))
                                {
                                    string json = JsonConvert.SerializeObject(PostLost);
                                    sw.Write(json);
                                }
                            }

                        }
                        break;
                    case ModelGroup.ModelState.产线不符:
                        break;
                    case ModelGroup.ModelState.厚度不符:
                        break;
                    case ModelGroup.ModelState.状态不符:
                        message = $"光固化{modelGroup.Slots[0].modelId}状态不符，未上传数据";
                        break;
                    case ModelGroup.ModelState.未识别:
                        message = $"光固化{modelGroup.Slots[0].modelId}无法识别，未上传数据";
                        break;
                    case ModelGroup.ModelState.废弃:
                        message = $"光固化{modelGroup.Slots[0].modelId}已废弃，未上传数据";
                        break;
                    case ModelGroup.ModelState.无信息:
                        var name = modelGroup.Slots[0].modelId.Replace("*", "_");
                        //var floderPath = $"{DataPathcs.GetConnectionStringsConfig("Imagepath")}{name}";
                        var floderPath = modelGroup.Slots[0].floderPath;
                        //if (name == "NoRead")
                        //{
                        //    return ($"光固化为空载具，未上传数据");
                        //}
                        //else
                        //{
                        if (!Directory.Exists(floderPath))
                        {
                            Directory.CreateDirectory(floderPath);
                        }
                        LogWrite($"光固化{modelGroup.Slots[0].modelId}未上传数据，已保存至{floderPath}");
                        using (var sw = new StreamWriter($"{floderPath}\\{name}.json", false))
                        {
                            var json = JsonConvert.SerializeObject(value1);
                            sw.Write(json);
                        }
                        //SaveImage(modelGroup.Slots[0].ReadBitmap, modelGroup.Slots[0].modelId, modelGroup.Slots[0].floderPath);
                        message = $"光固化{modelGroup.Slots[0].modelId}未请求到信息，未上传数据";
                        //}
                        break;
                }
            }
            catch (Exception e)
            {
                LogWrite("压膜记录上传失败，原因：" + e.ToString());
            }
            return message;
        }

        public async Task<Tuple<string, int>> CheckModelId(ModelGroup modelGroup, string Url, string Material_lot, string ProductionLine, string Materialthickness, string Material, string ResinType, string FormulaName)
        {
            int Checkstate = 0;
            string retval = "";
            string MaterialSubType = "";
            try
            {

                //获取卷材信息
                if (String.IsNullOrEmpty(Material_lot))
                {
                    retval = "无卷材信息,请扫码后作业!";
                    return new Tuple<string, int>(retval, 3);
                }
                var sublotresult = await HttpService.GetAsync($"{Url}rest/sublots/{Material_lot}").ConfigureAwait(false);
                if (sublotresult.Item2 == 200)
                {
                    SublotsData sublots = JsonConvert.DeserializeObject<SublotsData>(sublotresult.Item1);
                    Dictionary<string, string> caseDic = new Dictionary<string, string>();
                    foreach (var keypara in sublots.description)
                    {
                        caseDic.Add(keypara.key, keypara.value);
                    }
                    Materialthickness = caseDic["thickness"];
                    //RemainingQuantity = sublots.remainingQuantity;
                    Material = caseDic["filmType"];
                    MaterialSubType = caseDic["subType"];
                }
                else
                {
                    retval = $"{Material_lot},获取卷材信息失败！{sublotresult.Item2}:{sublotresult.Item1}";
                    return new Tuple<string, int>(retval, 1);
                }
                //获取ID信息_V2
                var modelresult = await HttpService.GetAsync($"{Url}rest/models/{modelGroup.Slots[0].modelId}?deviceCode={DeviceID}&currentProductionType=thermoformming").ConfigureAwait(false);
                string _thickness = "";
                string _factorynum = "";
                string _resinType = "";
                string _country = "";

                if (modelresult.Item2 == 200)
                {
                    ModelData model_data = JsonConvert.DeserializeObject<ModelData>(modelresult.Item1);
                    alignerid= model_data.alignerId;
                    _thickness = model_data.alignerSpec.thickness;
                    _factorynum = model_data.productionline;
                    _resinType = model_data.resinType;
                    modelGroup.Slots[0].modelState = ModelGroup.ModelState.OK;
                    if (model_data.status != "INIT" && model_data.status != "FORMED_DONE" && model_data.status != "MARKED_DONE")
                    {
                        modelGroup.Slots[0].modelState = ModelGroup.ModelState.状态不符;
                        retval = $"光固化{modelGroup.Slots[0].modelId}状态为{model_data.status},不符合要求";
                        return new Tuple<string, int>(retval, 1);
                    }
                    if (model_data.currentProduction != null && !model_data.currentProduction.canProduct)
                    {
                        modelGroup.Slots[0].modelState = ModelGroup.ModelState.委外牙不放行;
                        retval = $"光固化{modelGroup.Slots[0].modelId}委外牙不放行,原因：" + model_data.currentProduction.message;
                        return new Tuple<string, int>(retval, 1);
                    }
                    if (_thickness != Materialthickness)
                    {
                        modelGroup.Slots[0].modelState = ModelGroup.ModelState.厚度不符;
                        retval = $"光固化{modelGroup.Slots[0].modelId}厚度与膜片厚度不匹配";
                        return new Tuple<string, int>(retval, 1);
                    }
                    //if (_resinType != ResinType)
                    //{
                    //    modelGroup.Slots[0].modelState = ModelGroup.ModelState.树脂不符;
                    //    retval = $"光固化{modelGroup.Slots[0].modelId}树脂与配方树脂不匹配";
                    //    return new Tuple<string, int>(retval, 1);
                    //}
                    //防龋病例防呆
                    if (model_data.order.antiCaries)
                    {
                        if (Material + MaterialSubType == "MCP2")
                        {
                            modelGroup.Slots[0].modelState = ModelGroup.ModelState.材料不符;
                            retval = $"光固化{modelGroup.Slots[0].modelId}是防龋订单，不能使用MCP2，当前是{Material + MaterialSubType}";
                            return new Tuple<string, int>(retval, 1);
                        }
                    }
                    //校验材料类型
                    if (model_data.alignerSpec.material != Material)
                    {
                        modelGroup.Slots[0].modelState = ModelGroup.ModelState.材料不符;
                        retval = $"光固化{modelGroup.Slots[0].modelId}材料类型与膜片材料类型不匹配";
                        return new Tuple<string, int>(retval, 1);
                    }
                    else
                    {

                    }
                    if (!model_data.order.org_country.Contains("中国") && model_data.alignerSpec.material == "MCP")
                    {
                        if (model_data.order.org_country.Contains("澳大利亚"))
                        {
                            if (Material + MaterialSubType != "MCP2" && Material + MaterialSubType != "MCP1")
                            {
                                modelGroup.Slots[0].modelState = ModelGroup.ModelState.材料不符;
                                retval = $"光固化{modelGroup.Slots[0].modelId}是澳大利亚订单，必须使用MCP1或MCP2，当前是{Material + MaterialSubType}";
                                return new Tuple<string, int>(retval, 1);
                            }
                        }
                        else
                        {
                            if (Material + MaterialSubType != "MCP1")
                            {
                                modelGroup.Slots[0].modelState = ModelGroup.ModelState.材料不符;
                                retval = $"光固化{modelGroup.Slots[0].modelId}是其他国外订单，必须使用MCP1，当前是{Material + MaterialSubType}";
                                return new Tuple<string, int>(retval, 1);
                            }
                        }
                    }
                    if (!model_data.remade)
                    {
                        ////完保配方非完保牙
                        //if (FormulaName.Split('-').Length > 4 && FormulaName.Split('-')[4] == "R")
                        //{

                        //}
                        //else
                        //{

                        //}
                    }
                    if (_factorynum != ProductionLine)
                    {
                        modelGroup.Slots[0].modelState = ModelGroup.ModelState.产线不符;
                        retval = $"光固化{modelGroup.Slots[0].modelId}产线信息不匹配";
                        return new Tuple<string, int>(retval, 1);
                    }
                }
                else
                {
                    retval = $"modelId:{modelGroup.Slots[0].modelId}获取信息失败:{modelresult.Item1},代码{modelresult.Item2}";
                    switch (modelresult.Item2)
                    {
                        case 404:
                            modelGroup.Slots[0].modelState = ModelGroup.ModelState.无信息;
                            Checkstate = 0;
                            break;
                        case 400:
                            modelGroup.Slots[0].modelState = ModelGroup.ModelState.废弃;
                            Checkstate = 0;
                            break;
                        case 403:
                            modelGroup.Slots[0].modelState = ModelGroup.ModelState.状态不符;
                            Checkstate = 1;
                            break;
                        default:
                            modelGroup.Slots[0].modelState = ModelGroup.ModelState.无信息;
                            Checkstate = 0;
                            break;
                    }
                }
            }
            catch (Exception e)
            {
                modelGroup.Slots[0].modelState = ModelGroup.ModelState.无信息;
                Checkstate = 1;
                LogWrite("校验光固化ID出错，原因：" + e.ToString());
            }


            return new Tuple<string, int>(retval, Checkstate);
        }

        private void MainForm_FormClosed(object sender, FormClosedEventArgs e)
        {
            if (CCD != null)
            {
                CCD.Dispose();
            }
            Process[] processes = Process.GetProcessesByName("SDTS_TurnLaminators"); // 例如，关闭名为notepad的进程

            foreach (Process process in processes)
            {
                process.Kill(); // 结束进程
            }
        }

        private void  button2_Click(object sender, EventArgs e)
        {

            //SelectedHeatingFormula = _bll.GetAllQuery().Where(p => p.Materialthickness == "0.76" && p.Material == "MCP").FirstOrDefault();
            //UpRead();
            //手工压膜记录校验
            test2();
          
        }
        public async Task test2()
        {
            var url = $"{MESHeader}rest/productionRecords?modelId=c1CJL&productionType=manualThermoformming";
            var IsNeedToThermoforming = await HttpService.GetAsync(url).ConfigureAwait(false);
            var IsThermoformming = JsonConvert.DeserializeObject<IsThermoformming[]>(IsNeedToThermoforming.Item1);
            if (IsThermoformming.Length > 0)
            {
                LogWrite("已经存在手工压膜记录，无法上传");
                MessageBox.Show("已经存在手工压膜记录，无法上传");
            }
        }

        private void timer1_Tick_1(object sender, EventArgs e)
        {
            try
            {
                float _pressurenow = client.ReadHoldingRegisters(Convert.ToInt16(600), 1)[0];
                lblpressurenow.Text = (_pressurenow / 1000).ToString();
                //上料识别
                if (client.ReadCoils(101, 1)[0])
                {
                    //Thread.Sleep(100);
                    client.WriteSingleCoil(101, false);
                    client.WriteSingleCoil(203, true);
                    LogWrite("收到拍照信号");
                    //Task.Run(UpRead).ConfigureAwait(false);
                    UpRead();
                }
                //合模信号
                if (client.ReadCoils(100, 1)[0])
                {
                    //Thread.Sleep(100);
                    client.WriteSingleCoil(100, false);
                    lblfilmnum.Text = (Convert.ToInt32(lblfilmnum.Text) + 1).ToString();
                    LogWrite("收到合模信号");
                }
            }
            catch (Exception ex)
            {

            }
            Thread.Sleep(20);
        }
    }
}
