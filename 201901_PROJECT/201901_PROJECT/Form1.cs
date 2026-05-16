using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using System.Threading;
using WebSocketSharp;
using System.Net;
using System.IO;
using Newtonsoft.Json.Linq;
using System.Security.Cryptography;
using OpenQA.Selenium;
using OpenQA.Selenium.Chrome;
using System.IdentityModel.Tokens.Jwt;
using Binance.Net;
using Binance.Net.Objects;
// "	"
namespace _201901_PROJECT
{
    public partial class Form1 : Form
    {
        static int MEMORY_BUFF_SIZE = 500;
        static int CHART_NUM = 180;
        static int HOGA_NUM = 10;
        static int SORT_NUM = 5;
        static Color C_UP = Color.FromArgb(220, 100, 100);
        static Color C_DOWN = Color.FromArgb(100, 100, 220);
        static Color C_CEN = Color.FromArgb(180, 180, 180);
        static Color C_UPBIT = Color.FromArgb(220, 100, 100);
        static Color C_BINANCE = Color.FromArgb(100, 220, 100);
        static Color C_20 = Color.FromArgb(20, 20, 20);
        static Color C_50 = Color.FromArgb(50, 50, 50);
        static double UPBIT_KRW_FEE = 0.0005;
        static double UPBIT_TRADE_FEE = 0.0025;
        static double BINANCE_TRADE_FEE = 0.001;

        double RATE_THREASHOLD = 0.3;
        bool SERVER = false;
        bool SORT = false;
        int STATE = 0;
        int BINANCE_CONN_COUNT = 0;
        int UPBIT_BANK_COUNTER = 601;
        int BINANCE_BANK_COUNTER = 601;

        IWebDriver DRIVER;
        WebSocket UPBIT_CLIENT;
        WebSocket UPBIT_CLIENT_BTC;
        BinanceClient BINANCE_CLIENT = new BinanceClient();
        Thread BINANCE_TD;
        Thread CHART_TD;
        Thread SORT1_TD;
        Thread SORT2_TD;
        Thread TRADE_UPBIT_TD;
        Thread TRADE_BINANCE_TD;
        System.Threading.Timer TIMERTHREAD;
        delegate void TimerEventFiredDelegate();
        void CallBack(Object state) { BeginInvoke(new TimerEventFiredDelegate(THREAD)); }

        // CHART DATA
        double[,,,] UPBIT_CHART_SET = new double[2, 2, MEMORY_BUFF_SIZE, CHART_NUM];    // KRW-BTC, AP-BP, COIN, HOGA
        double[,,,] BINANCE_CHART_SET = new double[2, 2, MEMORY_BUFF_SIZE, CHART_NUM];  // USDT-BTC, AP-BP, COIN, HOGA
        // HOGA DATA
        double[,,,] UPBIT_HOGA_SET = new double[2, 4, MEMORY_BUFF_SIZE, HOGA_NUM];      // KRW-BTC, AP-BP-AC-BC, COIN, HOGA
        double[,,,] BINANCE_HOGA_SET = new double[2, 4, MEMORY_BUFF_SIZE, HOGA_NUM];    // USDT-BTC, AP-BP-AC-BC, COIN, HOGA
        // SORT DATA
        string[,] GRID0 = new string[4, SORT_NUM];                                      // MAX, START_MARKET, INDEX, END_MARKET
        string[,] GRID1 = new string[4, SORT_NUM];
        string[,] GRID2 = new string[4, SORT_NUM];
        string[,] GRID3 = new string[4, SORT_NUM];
        string[,] GRID4 = new string[4, SORT_NUM];
        string[,] GRID5 = new string[4, SORT_NUM];
        string[,] GRID6 = new string[4, SORT_NUM];
        string[,] GRID7 = new string[4, SORT_NUM];

        // FORM----------------------------------------------------------------------------
        public Form1()
        {
            InitializeComponent();
        }
        private void Form1_Load(object sender, EventArgs e)
        {
            PROGRAM_INIT();
        }
        private void Form1_FormClosing(object sender, FormClosingEventArgs e)
        {
            if (SERVER)
            {
                SERVER = false;
                UPBIT_CLIENT.Close();
                UPBIT_CLIENT_BTC.Close();
                TIMERTHREAD.Change(Timeout.Infinite, Timeout.Infinite);
                BINANCE_CLIENT.Dispose();
                DELAY(500);
            }
        }

        // INIT
        private void PROGRAM_INIT()
        {
            BINANCE_CLIENT.SetApiCredentials("{BINANCE_API_KEY}", "{BINANCE_API_SECRET}");
            UPBIT_ORDERBOOK();
            UPBIT_ORDERBOOK_BTC();
            DOLLAR_RATE();
            GRIDINIT2();
            GRIDINIT8();
            GRIDINIT3();
            GRIDINIT4();

            string filename = @"_data\grid9.txt";
            if (File.Exists(filename))
            {
                string[] chk_data = FILEREAD(filename);
                GRIDINIT9(chk_data);
                SetText1("grid9 : " + chk_data.Length.ToString() + "\r\n");
            }
            filename = @"_data\grid1.txt";
            if (File.Exists(filename))
            {
                string[] data = FILEREAD(filename);
                GRIDINIT1(data);
                SetText1("grid1 : " + data.Length.ToString() + "\r\n");
            }

            filename = @"_data\grid6.txt";
            if (File.Exists(filename))
            {
                string[] data = FILEREAD(filename);
                GRIDINIT6(data);
                SetText1("grid6 : " + data.Length.ToString() + "\r\n");
            }
            filename = @"_data\grid7.txt";
            if (File.Exists(filename))
            {
                string[] data = FILEREAD(filename);
                GRIDINIT7(data);
                SetText1("grid7 : " + data.Length.ToString() + "\r\n");
            }

            dataGridView3.Rows.Clear();
            UPBIT_BANK_CHK();
            dataGridView4.Rows.Clear();
            BINANCE_BANK_CHK();
            SetText1("READY\r\n");
        }
        private string[,] INIT(string[] data_buff_buff)
        {
            int i = 0;
            int count = 0;
            for (i = 0; i < data_buff_buff.Length; i++) if (data_buff_buff[i].Substring(0, 2) != "//") count++;
            string[] data_buff = new string[count];
            count = 0;
            for (i = 0; i < data_buff_buff.Length; i++) if (data_buff_buff[i].Substring(0, 2) != "//") data_buff[count++] = data_buff_buff[i];
            string[] coin_list = new string[data_buff.Length];
            string[,] data = new string[5, data_buff.Length];
            for (i = 0; i < data_buff.Length; i++)
            {
                data[0, i] = coin_list[i] = data_buff[i].Substring(0, data_buff[i].IndexOf("	"));
                data_buff[i] = TEXT_CUT(data_buff[i], "	");
                data_buff[i] = TEXT_CUT(data_buff[i], "	");
            }
            string[,] upbit_buff = UPBIT_COIN_LISTUP(coin_list);
            for (i = 0; i < data_buff.Length; i++)
            {
                data[1, i] = upbit_buff[0, i];
                data[2, i] = upbit_buff[1, i];
            }
            string[,] binance_buff = BINANCE_COIN_LISTUP(coin_list);
            for (i = 0; i < data_buff.Length; i++)
            {
                data[3, i] = binance_buff[0, i];
                data[4, i] = binance_buff[1, i];
            }
            return data;
        }
        private void GRIDINIT1(string[] data)
        {
            int i = 0;
            int j = 0;
            int columns_num = 23;
            DataGridViewTextBoxColumn[] GRID = new DataGridViewTextBoxColumn[columns_num];
            dataGridView1.DefaultCellStyle.BackColor = C_20;
            dataGridView1.DefaultCellStyle.ForeColor = C_CEN;
            dataGridView1.AdvancedColumnHeadersBorderStyle.All = DataGridViewAdvancedCellBorderStyle.None;
            dataGridView1.AdvancedCellBorderStyle.All = DataGridViewAdvancedCellBorderStyle.None;
            dataGridView1.ColumnHeadersDefaultCellStyle.BackColor = C_20;
            dataGridView1.ColumnHeadersDefaultCellStyle.ForeColor = C_CEN;
            dataGridView1.AllowUserToAddRows = false;
            dataGridView1.Columns.Clear();
            for (i = 0; i < columns_num; i++)
            {
                GRID[i] = new DataGridViewTextBoxColumn();
                GRID[i].Name = "text";
            }
            GRID[0].HeaderText = "COIN";
            GRID[1].HeaderText = "U KRW";
            GRID[2].HeaderText = "U BTC";
            GRID[3].HeaderText = "B USDT";
            GRID[4].HeaderText = "B BTC";
            GRID[5].HeaderText = "TIME";
            GRID[6].HeaderText = "";
            GRID[7].HeaderText = "UP KA";
            GRID[8].HeaderText = "UP KB";
            GRID[9].HeaderText = "UP BA";
            GRID[10].HeaderText = "UP BB";
            GRID[11].HeaderText = "BI UA";
            GRID[12].HeaderText = "BI UB";
            GRID[13].HeaderText = "BI BA";
            GRID[14].HeaderText = "BI BB";
            GRID[15].HeaderText = "[U]KCK";
            GRID[16].HeaderText = "[U]KCU";
            GRID[17].HeaderText = "[U]KCB";
            GRID[18].HeaderText = "[U]BCB";
            GRID[19].HeaderText = "[B]UCU";
            GRID[20].HeaderText = "[B]UCK";
            GRID[21].HeaderText = "[B]UCB";
            GRID[22].HeaderText = "[B]BCB";
            for (i = 0; i < columns_num; i++)
            {
                dataGridView1.Columns.Add(GRID[i]);
                dataGridView1.Columns[i].Width = (i == 0) ? 83 : 80;
            }
            dataGridView1.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.BottomRight;
            dataGridView1.DefaultCellStyle.Alignment = DataGridViewContentAlignment.BottomRight;
            dataGridView1.Rows.Clear();
            dataGridView1.EnableHeadersVisualStyles = false;
            dataGridView1.RowHeadersVisible = false;
            dataGridView1.Columns[1].HeaderCell.Style.ForeColor = C_UPBIT;
            dataGridView1.Columns[2].HeaderCell.Style.ForeColor = C_UPBIT;
            dataGridView1.Columns[3].HeaderCell.Style.ForeColor = C_BINANCE;
            dataGridView1.Columns[4].HeaderCell.Style.ForeColor = C_BINANCE;
            dataGridView1.Columns[7].HeaderCell.Style.ForeColor = C_UPBIT;
            dataGridView1.Columns[8].HeaderCell.Style.ForeColor = C_UPBIT;
            dataGridView1.Columns[9].HeaderCell.Style.ForeColor = C_UPBIT;
            dataGridView1.Columns[10].HeaderCell.Style.ForeColor = C_UPBIT;
            dataGridView1.Columns[11].HeaderCell.Style.ForeColor = C_BINANCE;
            dataGridView1.Columns[12].HeaderCell.Style.ForeColor = C_BINANCE;
            dataGridView1.Columns[13].HeaderCell.Style.ForeColor = C_BINANCE;
            dataGridView1.Columns[14].HeaderCell.Style.ForeColor = C_BINANCE;
            dataGridView1.Columns[15].HeaderCell.Style.ForeColor = C_UPBIT;
            dataGridView1.Columns[16].HeaderCell.Style.ForeColor = C_UPBIT;
            dataGridView1.Columns[17].HeaderCell.Style.ForeColor = C_UPBIT;
            dataGridView1.Columns[18].HeaderCell.Style.ForeColor = C_UPBIT;
            dataGridView1.Columns[19].HeaderCell.Style.ForeColor = C_BINANCE;
            dataGridView1.Columns[20].HeaderCell.Style.ForeColor = C_BINANCE;
            dataGridView1.Columns[21].HeaderCell.Style.ForeColor = C_BINANCE;
            dataGridView1.Columns[22].HeaderCell.Style.ForeColor = C_BINANCE;

            string[,] set = INIT(data);
            for (i = 0; i < data.Length; i++)
            {
                string[] row = new string[columns_num];
                for (j = 0; j < columns_num; j++) row[j] = (j < 5) ? set[j, i] : "0";
                dataGridView1.Rows.Add(row);
            }
            if ((data.Length > 0) && (dataGridView1.CurrentCell != null)) dataGridView1.CurrentCell.Selected = false;
        }
        private void GRIDINIT2()
        {
            int i = 0;
            int columns_num = 23;
            DataGridViewTextBoxColumn[] GRID = new DataGridViewTextBoxColumn[columns_num];
            dataGridView2.DefaultCellStyle.BackColor = C_20;
            dataGridView2.DefaultCellStyle.ForeColor = C_CEN;
            dataGridView2.AdvancedColumnHeadersBorderStyle.All = DataGridViewAdvancedCellBorderStyle.None;
            dataGridView2.AdvancedCellBorderStyle.All = DataGridViewAdvancedCellBorderStyle.None;
            dataGridView2.ColumnHeadersDefaultCellStyle.BackColor = C_20;
            dataGridView2.ColumnHeadersDefaultCellStyle.ForeColor = C_CEN;
            dataGridView2.AllowUserToAddRows = false;
            dataGridView2.Columns.Clear();
            for (i = 0; i < columns_num; i++)
            {
                GRID[i] = new DataGridViewTextBoxColumn();
                GRID[i].Name = "text";
            }
            GRID[0].HeaderText = "START";
            for (i = 1; i < columns_num - 1; i++) GRID[i].HeaderText = (i * 20).ToString() + "만";
            GRID[columns_num - 1].HeaderText = "END";
            for (i = 0; i < columns_num; i++)
            {
                dataGridView2.Columns.Add(GRID[i]);
                dataGridView2.Columns[i].Width = 80;
            }
            dataGridView2.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.BottomRight;
            dataGridView2.DefaultCellStyle.Alignment = DataGridViewContentAlignment.BottomRight;
            dataGridView2.Rows.Clear();
            dataGridView2.EnableHeadersVisualStyles = false;
            dataGridView2.RowHeadersVisible = false;
        }
        private void GRIDINIT3()
        {
            int i = 0;
            int columns_num = 12;
            DataGridViewTextBoxColumn[] GRID = new DataGridViewTextBoxColumn[columns_num];
            dataGridView3.DefaultCellStyle.BackColor = C_20;
            dataGridView3.DefaultCellStyle.ForeColor = C_CEN;
            dataGridView3.AdvancedColumnHeadersBorderStyle.All = DataGridViewAdvancedCellBorderStyle.None;
            dataGridView3.AdvancedCellBorderStyle.All = DataGridViewAdvancedCellBorderStyle.None;
            dataGridView3.ColumnHeadersDefaultCellStyle.BackColor = C_20;
            dataGridView3.ColumnHeadersDefaultCellStyle.ForeColor = C_CEN;
            dataGridView3.AllowUserToAddRows = false;
            dataGridView3.Columns.Clear();
            for (i = 0; i < columns_num; i++)
            {
                GRID[i] = new DataGridViewTextBoxColumn();
                GRID[i].Name = "text";
            }
            GRID[0].HeaderText = "상태";
            GRID[1].HeaderText = "시작";
            GRID[2].HeaderText = "종료";
            GRID[3].HeaderText = "원금";
            GRID[4].HeaderText = "코인";
            GRID[5].HeaderText = "갯수";
            GRID[6].HeaderText = "갯수";
            GRID[7].HeaderText = "코인";
            GRID[8].HeaderText = "기대";
            GRID[9].HeaderText = "수익";
            GRID[10].HeaderText = "시간";
            GRID[11].HeaderText = "UUID";
            for (i = 0; i < columns_num; i++)
            {
                dataGridView3.Columns.Add(GRID[i]);
                if ((i == 1) || (i == 2) || (i == 10)) dataGridView3.Columns[i].Width = 90;
                else dataGridView3.Columns[i].Width = 70;
            }
            dataGridView3.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.BottomRight;
            dataGridView3.DefaultCellStyle.Alignment = DataGridViewContentAlignment.BottomRight;
            dataGridView3.Rows.Clear();
            dataGridView3.EnableHeadersVisualStyles = false;
            dataGridView3.RowHeadersVisible = false;
        }
        private void GRIDINIT4()
        {
            int i = 0;
            int columns_num = 12;
            DataGridViewTextBoxColumn[] GRID = new DataGridViewTextBoxColumn[columns_num];
            dataGridView4.DefaultCellStyle.BackColor = C_20;
            dataGridView4.DefaultCellStyle.ForeColor = C_CEN;
            dataGridView4.AdvancedColumnHeadersBorderStyle.All = DataGridViewAdvancedCellBorderStyle.None;
            dataGridView4.AdvancedCellBorderStyle.All = DataGridViewAdvancedCellBorderStyle.None;
            dataGridView4.ColumnHeadersDefaultCellStyle.BackColor = C_20;
            dataGridView4.ColumnHeadersDefaultCellStyle.ForeColor = C_CEN;
            dataGridView4.AllowUserToAddRows = false;
            dataGridView4.Columns.Clear();
            for (i = 0; i < columns_num; i++)
            {
                GRID[i] = new DataGridViewTextBoxColumn();
                GRID[i].Name = "text";
            }
            GRID[0].HeaderText = "상태";
            GRID[1].HeaderText = "시작";
            GRID[2].HeaderText = "종료";
            GRID[3].HeaderText = "원금";
            GRID[4].HeaderText = "코인";
            GRID[5].HeaderText = "갯수";
            GRID[6].HeaderText = "개당";
            GRID[7].HeaderText = "코인";
            GRID[8].HeaderText = "기대";
            GRID[9].HeaderText = "수익";
            GRID[10].HeaderText = "시간";
            GRID[11].HeaderText = "UUID";
            for (i = 0; i < columns_num; i++)
            {
                dataGridView4.Columns.Add(GRID[i]);
                if ((i == 1) || (i == 2) || (i == 10)) dataGridView4.Columns[i].Width = 90;
                else dataGridView4.Columns[i].Width = 70;
            }
            dataGridView4.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.BottomRight;
            dataGridView4.DefaultCellStyle.Alignment = DataGridViewContentAlignment.BottomRight;
            dataGridView4.Rows.Clear();
            dataGridView4.EnableHeadersVisualStyles = false;
            dataGridView4.RowHeadersVisible = false;
        }
        private void GRIDINIT6(string[] data)
        {
            int i = 0;
            int columns_num = 5;
            DataGridViewTextBoxColumn[] GRID = new DataGridViewTextBoxColumn[columns_num];
            dataGridView6.DefaultCellStyle.BackColor = C_20;
            dataGridView6.DefaultCellStyle.ForeColor = C_CEN;
            dataGridView6.AdvancedColumnHeadersBorderStyle.All = DataGridViewAdvancedCellBorderStyle.None;
            dataGridView6.AdvancedCellBorderStyle.All = DataGridViewAdvancedCellBorderStyle.None;
            dataGridView6.ColumnHeadersDefaultCellStyle.BackColor = C_20;
            dataGridView6.ColumnHeadersDefaultCellStyle.ForeColor = C_CEN;
            dataGridView6.AllowUserToAddRows = false;
            dataGridView6.Columns.Clear();
            for (i = 0; i < columns_num; i++)
            {
                GRID[i] = new DataGridViewTextBoxColumn();
                GRID[i].Name = "text";
            }
            GRID[0].HeaderText = "MARKET";
            GRID[1].HeaderText = "MP";
            GRID[2].HeaderText = "HP";
            GRID[3].HeaderText = "MA";
            GRID[4].HeaderText = "HA";
            for (i = 0; i < columns_num; i++)
            {
                dataGridView6.Columns.Add(GRID[i]);
                dataGridView6.Columns[i].Width = (i == 0) ? 80 : 48;
            }
            dataGridView6.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.BottomRight;
            dataGridView6.DefaultCellStyle.Alignment = DataGridViewContentAlignment.BottomRight;
            dataGridView6.Rows.Clear();
            dataGridView6.EnableHeadersVisualStyles = false;
            dataGridView6.RowHeadersVisible = false;
            dataGridView6.Columns[0].HeaderCell.Style.ForeColor = C_UPBIT;

            for (i = 0; i < data.Length; i++)
            {
                string[] row = INDEX_TAB(data[i]);
                dataGridView6.Rows.Add(row);
            }
            if ((dataGridView6.Rows.Count > 0) && (dataGridView6.CurrentCell != null)) dataGridView6.CurrentCell.Selected = false;
        }
        private void GRIDINIT7(string[] data)
        {
            int i = 0;
            int columns_num = 5;
            DataGridViewTextBoxColumn[] GRID = new DataGridViewTextBoxColumn[columns_num];
            dataGridView7.DefaultCellStyle.BackColor = C_20;
            dataGridView7.DefaultCellStyle.ForeColor = C_CEN;
            dataGridView7.AdvancedColumnHeadersBorderStyle.All = DataGridViewAdvancedCellBorderStyle.None;
            dataGridView7.AdvancedCellBorderStyle.All = DataGridViewAdvancedCellBorderStyle.None;
            dataGridView7.ColumnHeadersDefaultCellStyle.BackColor = C_20;
            dataGridView7.ColumnHeadersDefaultCellStyle.ForeColor = C_CEN;
            dataGridView7.AllowUserToAddRows = false;
            dataGridView7.Columns.Clear();
            for (i = 0; i < columns_num; i++)
            {
                GRID[i] = new DataGridViewTextBoxColumn();
                GRID[i].Name = "text";
            }
            GRID[0].HeaderText = "MARKET";
            GRID[1].HeaderText = "MP";
            GRID[2].HeaderText = "HP";
            GRID[3].HeaderText = "MA";
            GRID[4].HeaderText = "HA";
            for (i = 0; i < columns_num; i++)
            {
                dataGridView7.Columns.Add(GRID[i]);
                dataGridView7.Columns[i].Width = (i == 0) ? 80 : 48;
            }
            dataGridView7.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.BottomRight;
            dataGridView7.DefaultCellStyle.Alignment = DataGridViewContentAlignment.BottomRight;
            dataGridView7.Rows.Clear();
            dataGridView7.EnableHeadersVisualStyles = false;
            dataGridView7.RowHeadersVisible = false;
            dataGridView7.Columns[0].HeaderCell.Style.ForeColor = C_BINANCE;

            for (i = 0; i < data.Length; i++)
            {
                string[] row = INDEX_TAB(data[i]);
                dataGridView7.Rows.Add(row);
            }
            if ((dataGridView7.Rows.Count > 0) && (dataGridView7.CurrentCell != null)) dataGridView7.CurrentCell.Selected = false;
        }
        private void GRIDINIT8()
        {
            int i = 0;
            int columns_num = 23;
            DataGridViewTextBoxColumn[] GRID = new DataGridViewTextBoxColumn[columns_num];
            dataGridView8.DefaultCellStyle.BackColor = C_20;
            dataGridView8.DefaultCellStyle.ForeColor = C_CEN;
            dataGridView8.AdvancedColumnHeadersBorderStyle.All = DataGridViewAdvancedCellBorderStyle.None;
            dataGridView8.AdvancedCellBorderStyle.All = DataGridViewAdvancedCellBorderStyle.None;
            dataGridView8.ColumnHeadersDefaultCellStyle.BackColor = C_20;
            dataGridView8.ColumnHeadersDefaultCellStyle.ForeColor = C_CEN;
            dataGridView8.AllowUserToAddRows = false;
            dataGridView8.Columns.Clear();
            for (i = 0; i < columns_num; i++)
            {
                GRID[i] = new DataGridViewTextBoxColumn();
                GRID[i].Name = "text";
            }
            GRID[0].HeaderText = "START";
            for (i = 1; i < columns_num - 1; i++) GRID[i].HeaderText = (i * 200).ToString();
            GRID[columns_num - 1].HeaderText = "END";
            for (i = 0; i < columns_num; i++)
            {
                dataGridView8.Columns.Add(GRID[i]);
                dataGridView8.Columns[i].Width = 80;
            }
            dataGridView8.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.BottomRight;
            dataGridView8.DefaultCellStyle.Alignment = DataGridViewContentAlignment.BottomRight;
            dataGridView8.Rows.Clear();
            dataGridView8.EnableHeadersVisualStyles = false;
            dataGridView8.RowHeadersVisible = false;
        }
        private void GRIDINIT9(string[] data)
        {
            int i = 0;
            int columns_num = 11;
            DataGridViewTextBoxColumn[] GRID = new DataGridViewTextBoxColumn[columns_num];
            dataGridView9.DefaultCellStyle.BackColor = C_20;
            dataGridView9.DefaultCellStyle.ForeColor = C_CEN;
            dataGridView9.AdvancedColumnHeadersBorderStyle.All = DataGridViewAdvancedCellBorderStyle.None;
            dataGridView9.AdvancedCellBorderStyle.All = DataGridViewAdvancedCellBorderStyle.None;
            dataGridView9.ColumnHeadersDefaultCellStyle.BackColor = C_20;
            dataGridView9.ColumnHeadersDefaultCellStyle.ForeColor = C_CEN;
            dataGridView9.AllowUserToAddRows = false;
            dataGridView9.Columns.Clear();
            for (i = 0; i < columns_num; i++)
            {
                GRID[i] = new DataGridViewTextBoxColumn();
                GRID[i].Name = "text";
            }
            GRID[0].HeaderText = "COIN";
            GRID[1].HeaderText = "U FEE";
            GRID[2].HeaderText = "B FEE";
            GRID[3].HeaderText = "U AD1";
            GRID[4].HeaderText = "U AD2";
            GRID[5].HeaderText = "B AD1";
            GRID[6].HeaderText = "B AD2";
            GRID[7].HeaderText = "U MIN";
            GRID[8].HeaderText = "B MIN";
            GRID[9].HeaderText = "U SPE";
            GRID[10].HeaderText = "B SPE";
            for (i = 0; i < columns_num; i++)
            {
                dataGridView9.Columns.Add(GRID[i]);
                dataGridView9.Columns[i].Width = 70;
            }
            dataGridView9.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.BottomRight;
            dataGridView9.DefaultCellStyle.Alignment = DataGridViewContentAlignment.BottomRight;
            dataGridView9.Rows.Clear();
            dataGridView9.EnableHeadersVisualStyles = false;
            dataGridView9.RowHeadersVisible = false;
            dataGridView9.Columns[1].HeaderCell.Style.ForeColor = C_UPBIT;
            dataGridView9.Columns[2].HeaderCell.Style.ForeColor = C_BINANCE;
            dataGridView9.Columns[3].HeaderCell.Style.ForeColor = C_UPBIT;
            dataGridView9.Columns[4].HeaderCell.Style.ForeColor = C_UPBIT;
            dataGridView9.Columns[5].HeaderCell.Style.ForeColor = C_BINANCE;
            dataGridView9.Columns[6].HeaderCell.Style.ForeColor = C_BINANCE;
            dataGridView9.Columns[7].HeaderCell.Style.ForeColor = C_UPBIT;
            dataGridView9.Columns[8].HeaderCell.Style.ForeColor = C_BINANCE;
            dataGridView9.Columns[9].HeaderCell.Style.ForeColor = C_UPBIT;
            dataGridView9.Columns[10].HeaderCell.Style.ForeColor = C_BINANCE;
            for (i = 0; i < data.Length; i++)
            {
                if (data[i] != null)
                {
                    string[] row = new string[columns_num];
                    string[] val = INDEX_TAB(data[i]);
                    for (int j = 0; j < columns_num; j++) row[j] = (j < val.Length) ? val[j] : "0";
                    dataGridView9.Rows.Add(row);
                }
            }
            if ((dataGridView9.Rows.Count > 0) && (dataGridView9.CurrentCell != null)) dataGridView9.CurrentCell.Selected = false;
        }

        // API
        private string API_REQ(string url)
        {
            HttpWebRequest request;
            request = (HttpWebRequest)WebRequest.Create(url);
            request.Method = "GET";
            request.Accept = "application/json";
            request.ContentType = "application/json";
            HttpWebResponse response = (HttpWebResponse)request.GetResponse();
            if (response.StatusCode == HttpStatusCode.OK)
            {
                for (int i = 0; i < response.Headers.Count; i++)
                {
                    string txt = response.Headers[i].ToString();
                }
                StreamReader stream = new StreamReader(response.GetResponseStream(), System.Text.Encoding.Default);
                return stream.ReadToEnd();
            }
            else return null;
        }
        private String UPBIT_PRIVATE_REQUEST(string url, string query, string method)
        {
            string key = "{UPBIT_API_KEY}";
            string sec = "{UPBIT_API_SECRET}";
            TimeSpan diff = DateTime.Now - new DateTime(1970, 1, 1);
            var nonce = Convert.ToInt64(diff.TotalMilliseconds);
            JwtPayload payload;
            if (query == null) // 파라메타 없는 경우
            {
                payload = new JwtPayload
                {
                    { "access_key", key },
                    { "nonce", nonce }
                };
            }
            else // 파라메타 있는 경우
            {
                url += "?" + query;
                payload = new JwtPayload
                {
                    { "access_key", key },
                    { "nonce", nonce },
                    { "query", query }
                };
            }

            byte[] keyBytes = Encoding.Default.GetBytes(sec);
            var securityKey = new Microsoft.IdentityModel.Tokens.SymmetricSecurityKey(keyBytes);
            var credentials = new Microsoft.IdentityModel.Tokens.SigningCredentials(securityKey, "HS256");
            var header = new JwtHeader(credentials);
            var secToken = new JwtSecurityToken(header, payload);
            var jwtToken = new JwtSecurityTokenHandler().WriteToken(secToken);
            var authorizationToken = "Bearer " + jwtToken;

            HttpWebRequest request;
            request = (HttpWebRequest)WebRequest.Create(url);
            request.Headers.Add("Authorization", authorizationToken);
            request.Method = method;
            request.Accept = "application/json";
            request.ContentType = "application/json";
            try
            {
                HttpWebResponse response = (HttpWebResponse)request.GetResponse();
                //if (response.StatusCode == HttpStatusCode.OK)
                //{
                StreamReader stream = new StreamReader(response.GetResponseStream());
                return stream.ReadToEnd();
                //}
                //else return "StreamReader ERROR";

            }
            catch (WebException ex)
            {
                using (var stream = ex.Response.GetResponseStream())
                using (var reader = new StreamReader(stream))
                {
                    SetText1(reader.ReadToEnd() + "\r\n");
                }
                return "WebException ERROR";
            }
        }
        private string UPBIT_REQUEST_DATA(String ticket, int type, String[] codes)
        {
            // ticket : String
            // type : ticker(0), trade(1), orderbook(2)
            // codes : String[]
            int i = 0;
            string type_s = (type == 1) ? "trade" : (type == 2) ? "orderbook" : "ticker";
            string res = "[{\"ticket\":\"" + ticket + "\"},{\"type\":\"" + type_s + "\",\"codes\":[\"" + codes[0] + "\"";
            for (i = 1; i < codes.Length; i++) res += ",\"" + codes[i] + "\"";
            res += "]},{\"format\":\"SIMPLE\"}]";
            return res;
        }
        private string[,] UPBIT_COIN_LISTUP(string[] coin_list)
        {
            int i = 0;
            string[,] res = new string[2, coin_list.Length];
            string html = API_REQ("https://api.upbit.com/v1/market/all");
            while (html.Contains("market"))
            {
                html = TEXT_CUT(html, "market\":\"");
                string market_buff = html.Substring(0, html.IndexOf("\""));
                string base_buff = market_buff.Substring(0, market_buff.IndexOf("-"));
                string coin_buff = market_buff.Replace(base_buff + "-", "");

                for (i = 0; i < coin_list.Length; i++)
                {
                    if (coin_buff == coin_list[i])
                    {
                        if (base_buff == "KRW") { res[0, i] = market_buff; break; }
                        else if (base_buff == "BTC") { res[1, i] = market_buff; break; }
                    }
                }
            }
            return res;
        }
        private string[,] BINANCE_COIN_LISTUP(string[] coin_list)
        {
            int i = 0;
            string[,] res = new string[2, coin_list.Length];
            string html = API_REQ("https://api.binance.com/api/v3/ticker/bookTicker");
            while (html.Contains("symbol"))
            {
                html = TEXT_CUT(html, "symbol\":\"");
                string symbol = html.Substring(0, html.IndexOf("\""));

                for (i = 0; i < coin_list.Length; i++)
                {
                    if (BINANCE_CONVERT(coin_list[i]) + "USDT" == symbol) { res[0, i] = symbol; break; }
                    else if (BINANCE_CONVERT(coin_list[i]) + "BTC" == symbol) { res[1, i] = symbol; break; }
                }
            }
            return res;
        }
        private void DOLLAR_RATE()
        {
            string[] res = new string[2];
            string html = API_REQ("http://fx.kebhana.com/fxportal/jsp/RS/DEPLOY_EXRATE/fxrate_all.html");
            html = TEXT_CUT(html, "송금");
            html = TEXT_CUT(html, "1USD");
            html = TEXT_CUT(html, "buy'>");
            SetText3(html.Substring(0, html.IndexOf("<")));
            html = TEXT_CUT(html, "sell'>");
            SetText4(html.Substring(0, html.IndexOf("<")));
        }
        private double[,] BINANCE_ORDERBOOK_SINGLE(string market)
        {
            int i = 0;
            double[,] res = new double[4, HOGA_NUM];
            while (BINANCE_CONN_COUNT > 19) DELAY(100);
            string html = API_REQ("https://api.binance.com/api/v1/depth?symbol=" + market + "&limit=10");
            string bids = TEXT_CUT(html, "bids\":["); bids = bids.Substring(0, bids.IndexOf("asks"));
            string asks = TEXT_CUT(html, "asks\":[");
            while (bids.Contains("[\""))
            {
                bids = TEXT_CUT(bids, "[\"");
                res[1, i] = Convert.ToDouble(bids.Substring(0, bids.IndexOf("\",")));
                bids = TEXT_CUT(bids, ",\"");
                res[3, i] = Convert.ToDouble(bids.Substring(0, bids.IndexOf("\",")));
                i++;
            }
            i = 0;
            while (asks.Contains("[\""))
            {
                asks = TEXT_CUT(asks, "[\"");
                res[0, i] = Convert.ToDouble(asks.Substring(0, asks.IndexOf("\",")));
                asks = TEXT_CUT(asks, ",\"");
                res[2, i] = Convert.ToDouble(asks.Substring(0, asks.IndexOf("\",")));
                i++;
            }
            BINANCE_CONN_COUNT += 1;
            return res;
        }

        private string[,] UPBIT_REQUEST_전체입금주소확인()
        {
            int i = 0;
            int j = 0;
            int num = 0;
            string[,] addr = new string[5, MEMORY_BUFF_SIZE];
            string html = UPBIT_PRIVATE_REQUEST("https://api.upbit.com/v1/deposits/coin_addresses", null, "GET");
            if (!html.Contains("ERROR"))
            {
                while (html.Contains("\"currency\""))
                {
                    html = TEXT_CUT(html, "\"currency\":");
                    addr[0, num] = html.Substring(0, html.IndexOf("\",")).Replace("\"", ""); // 코인
                    html = TEXT_CUT(html, "\"deposit_address\":");
                    addr[3, num] = html.Substring(0, html.IndexOf(",")).Replace("\"", "");  // 1차주소
                    html = TEXT_CUT(html, "\"secondary_address\":");
                    addr[4, num] = html.Substring(0, html.IndexOf("}")).Replace("\"", "");  // 2차주소
                    if (addr[4, num] == "null") addr[4, num] = "";
                    if (addr[3, num] != "null") num++;
                }
            }
            else addr[0, 0] = "error";
            if (addr[0, 0] != "error")
            {
                string[,] res = new string[5, num];
                for (i = 0; i < num; i++) if (addr[0, i] != null) for (j = 0; j < 5; j++) res[j, i] = addr[j, i];
                return res;
            }
            else return null;
        }
        private string[] UPBIT_REQUEST_출금가능정보(string coin)
        {
            string[] data = new string[2];
            string para = "currency=" + coin;
            string html = UPBIT_PRIVATE_REQUEST("https://api.upbit.com/v1/withdraws/chance", para, "GET");
            if (!html.Contains("ERROR"))
            {
                try
                {
                    html = TEXT_CUT(html, "\"code\":");
                    bool chk = (coin == html.Substring(0, html.IndexOf(",")).Replace("\"", "")) ? true : false;
                    html = TEXT_CUT(html, "\"withdraw_fee\":");
                    data[0] = html.Substring(0, html.IndexOf(",")).Replace("\"", "");
                    html = TEXT_CUT(html, "\"is_coin\":");
                    if (chk) chk = Convert.ToBoolean(html.Substring(0, html.IndexOf(",")).Replace("\"", ""));
                    html = TEXT_CUT(html, "\"wallet_state\":");
                    if (chk) chk = ("working" == html.Substring(0, html.IndexOf(",")).Replace("\"", "")) ? true : false;
                    html = TEXT_CUT(html, "\"wallet_support\":");
                    string buff = html.Substring(0, html.IndexOf("]"));
                    if (chk) chk = (buff.Contains("deposit") && buff.Contains("withdraw")) ? true : false;
                    html = TEXT_CUT(html, "\"minimum\":");
                    data[1] = html.Substring(0, html.IndexOf(",")).Replace("\"", "");
                    if (!chk) data[0] = "error";
                }
                catch
                {
                    data[0] = "error";
                }
            }
            else data[0] = "error";
            return data;
        }
        private string[,] UPBIT_REQUEST_입금주소확인(string[,] coin_set)
        {
            int i = 0;
            int j = 0;
            int num = 0;
            string[,] addr = new string[5, coin_set.GetLength(1)];
            string html = UPBIT_PRIVATE_REQUEST("https://api.upbit.com/v1/deposits/coin_addresses", null, "GET");
            if (!html.Contains("ERROR"))
            {
                while (html.Contains("\"currency\""))
                {
                    html = TEXT_CUT(html, "\"currency\":");
                    string coin = html.Substring(0, html.IndexOf("\",")).Replace("\"", ""); // 코인
                    html = TEXT_CUT(html, "\"deposit_address\":");
                    string addr1 = html.Substring(0, html.IndexOf(",")).Replace("\"", "");  // 1차주소
                    html = TEXT_CUT(html, "\"secondary_address\":");
                    string addr2 = html.Substring(0, html.IndexOf("}")).Replace("\"", "");  // 2차주소
                    if (addr2 == "null") addr2 = "";
                    for (i = 0; i < coin_set.GetLength(1); i++) if (coin == coin_set[0, i]) break;
                    if (i != dataGridView1.Rows.Count)
                    {
                        addr[0, i] = coin;
                        addr[1, i] = coin_set[1, i];
                        addr[2, i] = coin_set[1, i];
                        addr[3, i] = addr1;
                        addr[4, i] = addr2;
                        num++;
                    }
                }
            }
            else addr[0, 0] = "error";
            if (addr[0, 0] != "error")
            {
                string[,] res = new string[5, num];
                num = 0;
                for (i = 0; i < addr.GetLength(1); i++)
                {
                    if (addr[0, i] != null)
                    {
                        for (j = 0; j < 5; j++) res[j, num] = addr[j, i];
                        num++;
                    }
                }
                return res;
            }
            else return null;
        }
        private string[,] UPBIT_REQUEST_마켓정보(string[,] market)
        {
            int i = 0;
            int num = 0;
            string[,] data = new string[2, market.GetLength(1) * 2];
            for (i = 0; i < market.GetLength(1); i++)
            {
                if ((market[0, i] != null) && (market[0, i] != ""))
                {
                    string para = "market=" + market[0, i];
                    string html = UPBIT_PRIVATE_REQUEST("https://api.upbit.com/v1/orders/chance", para, "GET");
                    if (!html.Contains("ERROR"))
                    {
                        html = TEXT_CUT(html, "\"bid\":");
                        html = TEXT_CUT(html, "\"min_total\":");
                        string bid_min = html.Substring(0, html.IndexOf("}")).Replace("\"", "");
                        html = TEXT_CUT(html, "\"ask\":");
                        html = TEXT_CUT(html, "\"min_total\":");
                        string ask_min = html.Substring(0, html.IndexOf("}")).Replace("\"", "");
                        html = TEXT_CUT(html, "\"state\":");
                        string state = html.Substring(0, html.IndexOf("}")).Replace("\"", "");
                        data[0, num] = market[0, i];
                        data[1, num] = (Convert.ToDouble(bid_min) > Convert.ToDouble(ask_min)) ? bid_min : ask_min;
                        num++;
                    }
                    DELAY(100);
                }

                if ((market[1, i] != null) && (market[1, i] != ""))
                {
                    string para = "market=" + market[1, i];
                    string html = UPBIT_PRIVATE_REQUEST("https://api.upbit.com/v1/orders/chance", para, "GET");
                    if (!html.Contains("ERROR"))
                    {
                        html = TEXT_CUT(html, "\"bid\":");
                        html = TEXT_CUT(html, "\"min_total\":");
                        string bid_min = html.Substring(0, html.IndexOf("}")).Replace("\"", "");
                        html = TEXT_CUT(html, "\"ask\":");
                        html = TEXT_CUT(html, "\"min_total\":");
                        string ask_min = html.Substring(0, html.IndexOf("}")).Replace("\"", "");
                        html = TEXT_CUT(html, "\"state\":");
                        string state = html.Substring(0, html.IndexOf("}")).Replace("\"", "");
                        data[0, num] = market[1, i];
                        data[1, num] = (Convert.ToDouble(bid_min) > Convert.ToDouble(ask_min)) ? bid_min : ask_min;
                        num++;
                    }
                    DELAY(100);
                }
            }
            string[,] res = new string[5, num];
            for (i = 0; i < num; i++)
            {
                res[0, i] = data[0, i];
                res[1, i] = data[1, i];
            }
            return res;
        }
        private string[,] UPBIT_REQUEST_BANK()
        {
            int i = 0;
            int num = 1;
            string[,] coin_set = new string[2, MEMORY_BUFF_SIZE];
            string html = UPBIT_PRIVATE_REQUEST("https://api.upbit.com/v1/accounts", null, "GET");
            if (!html.Contains("ERROR"))
            {
                while (html.Contains("\"currency\""))
                {
                    html = TEXT_CUT(html, "\"currency\":");
                    string coin = html.Substring(0, html.IndexOf(",")).Replace("\"", ""); // 코인
                    html = TEXT_CUT(html, "\"balance\":");
                    string amount = html.Substring(0, html.IndexOf(",")).Replace("\"", ""); // 갯수
                    html = TEXT_CUT(html, "\"avg_krw_buy_price\":");
                    string buy_price = html.Substring(0, html.IndexOf(",")).Replace("\"", ""); // 구매가
                    double price = (Convert.ToDouble(amount) * Convert.ToDouble(buy_price));
                    if (coin == "KRW")
                    {
                        SetText9(Math.Round(Convert.ToDouble(amount)).ToString());
                        coin_set[0, 0] = coin;
                        coin_set[1, 0] = amount;
                    }
                    else if (price > 10000)
                    {
                        coin_set[0, num] = coin;
                        coin_set[1, num] = amount;
                        num++;
                    }
                }
                string[,] res = new string[2, num];
                for (i = 0; i < num; i++)
                {
                    res[0, i] = coin_set[0, i];
                    res[1, i] = coin_set[1, i];
                }
                return res;
            }
            else { coin_set[0, 0] = "error"; return coin_set; }
        }
        private string[] UPBIT_REQUEST_주문(string market, string side, string volume, string price, string ord_type)
        {
            string[] res = new string[7];
            SetText21("주문 : " + market + " " + side + " " + volume + " " + price + " " + ord_type + "\r\n");
            string para = "market=" + market;
            para += "&side=" + side; // bid:매수, ask:매도
            para += "&volume=" + volume;
            para += "&price=" + price;
            para += "&ord_type=" + ord_type; // limit(지정가주문)
            string html = UPBIT_PRIVATE_REQUEST("https://api.upbit.com/v1/orders", para, "POST");

            if (!html.Contains("ERROR"))
            {
                html = TEXT_CUT(html, "\"uuid\":");
                res[0] = html.Substring(0, html.IndexOf(",")).Replace("\"", "");    // UUID
                html = TEXT_CUT(html, "\"price\":");
                res[1] = html.Substring(0, html.IndexOf(",")).Replace("\"", "");    // PRICE
                html = TEXT_CUT(html, "\"state\":");
                res[2] = html.Substring(0, html.IndexOf(",")).Replace("\"", "");    // 주문상태(wait:대기, done:끝)
                html = TEXT_CUT(html, "\"market\":");
                res[3] = html.Substring(0, html.IndexOf(",")).Replace("\"", "");    // 마켓
                html = TEXT_CUT(html, "\"remaining_volume\":");
                res[4] = html.Substring(0, html.IndexOf(",")).Replace("\"", "");    // 남은갯수
                html = TEXT_CUT(html, "\"paid_fee\":");
                res[5] = html.Substring(0, html.IndexOf(",")).Replace("\"", "");    // 지불된수수료
                html = TEXT_CUT(html, "\"executed_volume\":");
                res[6] = html.Substring(0, html.IndexOf(",")).Replace("\"", "");    // 체결갯수
            }
            else res[0] = "error : " + html;

            return res;
        }
        private string[] UPBIT_REQUEST_취소(string uuid)
        {
            string[] res = new string[7];
            SetText21("취소 : " + uuid + "\r\n");
            string para = "uuid=" + uuid;
            string html = UPBIT_PRIVATE_REQUEST("https://api.upbit.com/v1/order", para, "DELETE");

            if (!html.Contains("ERROR"))
            {
                html = TEXT_CUT(html, "\"uuid\":");
                res[0] = html.Substring(0, html.IndexOf(",")).Replace("\"", "");    // UUID
                html = TEXT_CUT(html, "\"price\":");
                res[1] = html.Substring(0, html.IndexOf(",")).Replace("\"", "");    // PRICE
                html = TEXT_CUT(html, "\"state\":");
                res[2] = html.Substring(0, html.IndexOf(",")).Replace("\"", "");    // 상태(wait:대기, done:끝)
                html = TEXT_CUT(html, "\"market\":");
                res[3] = html.Substring(0, html.IndexOf(",")).Replace("\"", "");    // 마켓
                html = TEXT_CUT(html, "\"remaining_volume\":");
                res[4] = html.Substring(0, html.IndexOf(",")).Replace("\"", "");    // 남은갯수
                html = TEXT_CUT(html, "\"paid_fee\":");
                res[5] = html.Substring(0, html.IndexOf(",")).Replace("\"", "");    // 지불된수수료
                html = TEXT_CUT(html, "\"executed_volume\":");
                res[6] = html.Substring(0, html.IndexOf(",")).Replace("\"", "");    // 체결갯수
            }
            else res[0] = "error";

            return res;
        }
        private string[] UPBIT_REQUEST_주문확인(string uuid)
        {
            string[] res = new string[7];
            SetText21("주문확인 : " + uuid + "\r\n");
            string para = "uuid=" + uuid;
            string html = UPBIT_PRIVATE_REQUEST("https://api.upbit.com/v1/order", para, "GET");
            if (!html.Contains("ERROR"))
            {
                html = TEXT_CUT(html, "\"uuid\":");
                res[0] = html.Substring(0, html.IndexOf(",")).Replace("\"", "");    // UUID
                html = TEXT_CUT(html, "\"price\":");
                res[1] = html.Substring(0, html.IndexOf(",")).Replace("\"", "");    // PRICE
                html = TEXT_CUT(html, "\"state\":");
                res[2] = html.Substring(0, html.IndexOf(",")).Replace("\"", "");    // 상태(wait:대기, done:끝)
                html = TEXT_CUT(html, "\"market\":");
                res[3] = html.Substring(0, html.IndexOf(",")).Replace("\"", "");    // 마켓
                html = TEXT_CUT(html, "\"remaining_volume\":");
                res[4] = html.Substring(0, html.IndexOf(",")).Replace("\"", "");    // 남은갯수
                html = TEXT_CUT(html, "\"paid_fee\":");
                res[5] = html.Substring(0, html.IndexOf(",")).Replace("\"", "");    // 지불된수수료
                html = TEXT_CUT(html, "\"executed_volume\":");
                res[6] = html.Substring(0, html.IndexOf(",")).Replace("\"", "");    // 체결갯수
            }
            else res[0] = "error";
            return res;
        }
        private string[] UPBIT_REQUEST_코인출금(string coin, string amount, string addr, string addr2)
        {
            string[] res = new string[8];
            SetText21("코인출금 : " + coin + " " + amount + " " + addr + " " + addr2 + "\r\n");
            string para = "currency=" + coin;
            para += "&amount=" + amount;
            para += "&address=" + addr;
            if (addr2 != null) para += "&secondary_address=" + addr2;
            string html = UPBIT_PRIVATE_REQUEST("https://api.upbit.com/v1/withdraws/coin", para, "POST");
            if (!html.Contains("ERROR"))
            {
                html = TEXT_CUT(html, "\"uuid\":");
                res[0] = html.Substring(0, html.IndexOf(",")).Replace("\"", "");
                html = TEXT_CUT(html, "\"currency\":");
                res[1] = html.Substring(0, html.IndexOf(",")).Replace("\"", "");    // 코인
                html = TEXT_CUT(html, "\"txid\":");
                res[2] = html.Substring(0, html.IndexOf(",")).Replace("\"", "");    // TX ID
                html = TEXT_CUT(html, "\"state\":");
                res[3] = html.Substring(0, html.IndexOf(",")).Replace("\"", "");    // 상태(processing:처리중, )
                html = TEXT_CUT(html, "\"created_at\":");
                res[4] = html.Substring(0, html.IndexOf(",")).Replace("\"", "");    // 요청시간
                html = TEXT_CUT(html, "\"done_at\":");
                res[5] = html.Substring(0, html.IndexOf(",")).Replace("\"", "");    // 완료시간
                html = TEXT_CUT(html, "\"amount\":");
                res[6] = html.Substring(0, html.IndexOf(",")).Replace("\"", "");    // 전송갯수
                html = TEXT_CUT(html, "\"fee\":");
                res[7] = html.Substring(0, html.IndexOf("}")).Replace("\"", "");    // 수수료
            }
            else res[0] = "error";
            return res;
        }
        private string[,] UPBIT_REQUEST_출금조회(string coin)
        {
            int i = 0;
            int j = 0;
            int num = 0;
            string[,] data = new string[8, 99];
            SetText21("출금조회 : " + coin + "\r\n");
            string para = "currency=" + coin;
            para += "&order_by=desc";
            string html = UPBIT_PRIVATE_REQUEST("https://api.upbit.com/v1/withdraws", para, "GET");
            if (!html.Contains("ERROR"))
            {
                while (html.Contains("withdraw"))
                {
                    html = TEXT_CUT(html, "\"uuid\":");
                    data[0, num] = html.Substring(0, html.IndexOf(",")).Replace("\"", "");
                    html = TEXT_CUT(html, "\"currency\":");
                    data[1, num] = html.Substring(0, html.IndexOf(",")).Replace("\"", "");    // 코인
                    html = TEXT_CUT(html, "\"txid\":");
                    data[2, num] = html.Substring(0, html.IndexOf(",")).Replace("\"", "");    // TX ID
                    html = TEXT_CUT(html, "\"state\":");
                    data[3, num] = html.Substring(0, html.IndexOf(",")).Replace("\"", "");    // 상태(ACCEPTED: )
                    html = TEXT_CUT(html, "\"created_at\":");
                    data[4, num] = html.Substring(0, html.IndexOf(",")).Replace("\"", "");    // 생성시간
                    html = TEXT_CUT(html, "\"done_at\":");
                    data[5, num] = html.Substring(0, html.IndexOf(",")).Replace("\"", "");    // 종료시간
                    html = TEXT_CUT(html, "\"amount\":");
                    data[6, num] = html.Substring(0, html.IndexOf(",")).Replace("\"", "");    // 출금갯수
                    html = TEXT_CUT(html, "\"fee\":");
                    data[7, num] = html.Substring(0, html.IndexOf("}")).Replace("\"", "");    // 수수료
                    num++;
                }
            }
            else data[0, 0] = "error";
            string[,] res = new string[8, num];
            for (j = 0; j < 8; j++) for (i = 0; i < num; i++) res[j, i] = data[j, i];
            return res;
        }
        private string[] UPBIT_REQUEST_개별출금조회(string uuid)
        {
            string[] res = new string[8];
            SetText21("개별출금조회 : " + uuid + "\r\n");
            string para = "uuid=" + uuid;
            string html = UPBIT_PRIVATE_REQUEST("https://api.upbit.com/v1/withdraw", para, "GET");
            if (!html.Contains("ERROR"))
            {
                html = TEXT_CUT(html, "\"uuid\":");
                res[0] = html.Substring(0, html.IndexOf(",")).Replace("\"", "");
                html = TEXT_CUT(html, "\"currency\":");
                res[1] = html.Substring(0, html.IndexOf(",")).Replace("\"", "");    // 코인
                html = TEXT_CUT(html, "\"txid\":");
                res[2] = html.Substring(0, html.IndexOf(",")).Replace("\"", "");    // TX ID
                html = TEXT_CUT(html, "\"state\":");
                res[3] = html.Substring(0, html.IndexOf(",")).Replace("\"", "");    // 상태(ACCEPTED: )
                html = TEXT_CUT(html, "\"created_at\":");
                res[4] = html.Substring(0, html.IndexOf(",")).Replace("\"", "");    // 생성시간
                html = TEXT_CUT(html, "\"done_at\":");
                res[5] = html.Substring(0, html.IndexOf(",")).Replace("\"", "");    // 종료시간
                html = TEXT_CUT(html, "\"amount\":");
                res[6] = html.Substring(0, html.IndexOf(",")).Replace("\"", "");    // 출금갯수
                html = TEXT_CUT(html, "\"fee\":");
                res[7] = html.Substring(0, html.IndexOf("}")).Replace("\"", "");    // 수수료
            }
            else res[0] = "error";
            return res;
        }
        private string[] UPBIT_REQUEST_입금조회(string coin, string txid)
        {
            string[] res = new string[8];
            SetText21("입금조회 : " + coin + " " + txid + "\r\n");
            string para = "currency=" + coin;
            para += "&order_by=desc";
            string html = UPBIT_PRIVATE_REQUEST("https://api.upbit.com/v1/deposits", para, "GET");
            if (!html.Contains("ERROR"))
            {
                while (html.Contains("deposit"))
                {
                    html = TEXT_CUT(html, "\"uuid\":");
                    res[0] = html.Substring(0, html.IndexOf(",")).Replace("\"", "");  // UUID
                    html = TEXT_CUT(html, "\"currency\":");
                    res[1] = html.Substring(0, html.IndexOf(",")).Replace("\"", "");  // 코인
                    html = TEXT_CUT(html, "\"txid\":");
                    res[2] = html.Substring(0, html.IndexOf(",")).Replace("\"", "");  // TX ID
                    html = TEXT_CUT(html, "\"state\":");
                    res[3] = html.Substring(0, html.IndexOf(",")).Replace("\"", "");  // 상태(ACCEPTED: )
                    html = TEXT_CUT(html, "\"created_at\":");
                    res[4] = html.Substring(0, html.IndexOf(",")).Replace("\"", "");  // 생성시간
                    html = TEXT_CUT(html, "\"done_at\":");
                    res[5] = html.Substring(0, html.IndexOf(",")).Replace("\"", "");  // 종료시간
                    html = TEXT_CUT(html, "\"amount\":");
                    res[6] = html.Substring(0, html.IndexOf(",")).Replace("\"", "");  // 입금갯수
                    html = TEXT_CUT(html, "\"fee\":");
                    res[7] = html.Substring(0, html.IndexOf("}")).Replace("\"", "");  // 수수료
                    if (txid == res[2]) break;
                }
            }
            else res[0] = "error";
            return res;
        }
        private string[] UPBIT_REQUEST_주문대기확인(string market)
        {
            string[] res = new string[7];
            SetText21("주문확인 : " + market + "\r\n");
            string para = "market=" + market;
            string html = UPBIT_PRIVATE_REQUEST("https://api.upbit.com/v1/orders", para, "GET");
            if (html == "[]") res[0] = "no";
            else if (!html.Contains("ERROR"))
            {
                html = TEXT_CUT(html, "\"uuid\":");
                res[0] = html.Substring(0, html.IndexOf(",")).Replace("\"", "");    // UUID
                html = TEXT_CUT(html, "\"price\":");
                res[1] = html.Substring(0, html.IndexOf(",")).Replace("\"", "");    // PRICE
                html = TEXT_CUT(html, "\"state\":");
                res[2] = html.Substring(0, html.IndexOf(",")).Replace("\"", "");    // 상태(wait:대기, done:끝)
                html = TEXT_CUT(html, "\"market\":");
                res[3] = html.Substring(0, html.IndexOf(",")).Replace("\"", "");    // 마켓
                html = TEXT_CUT(html, "\"remaining_volume\":");
                res[4] = html.Substring(0, html.IndexOf(",")).Replace("\"", "");    // 남은갯수
                html = TEXT_CUT(html, "\"paid_fee\":");
                res[5] = html.Substring(0, html.IndexOf(",")).Replace("\"", "");    // 지불된수수료
                html = TEXT_CUT(html, "\"executed_volume\":");
                res[6] = html.Substring(0, html.IndexOf(",")).Replace("\"", "");    // 체결갯수
            }
            else res[0] = "error";
            return res;
        }
        private string[,] UPBIT_REQUEST_입금대기확인(string coin)
        {
            int num = 0;
            string[,] data = new string[8, 99];
            SetText21("입금조회 : " + coin + "\r\n");
            string para = "currency=" + coin;
            para += "&order_by=desc";
            string html = UPBIT_PRIVATE_REQUEST("https://api.upbit.com/v1/deposits", para, "GET");
            if (!html.Contains("ERROR"))
            {
                while (html.Contains("deposit"))
                {
                    html = TEXT_CUT(html, "\"uuid\":");
                    data[0, num] = html.Substring(0, html.IndexOf(",")).Replace("\"", "");  // UUID
                    html = TEXT_CUT(html, "\"currency\":");
                    data[1, num] = html.Substring(0, html.IndexOf(",")).Replace("\"", "");  // 코인
                    html = TEXT_CUT(html, "\"txid\":");
                    data[2, num] = html.Substring(0, html.IndexOf(",")).Replace("\"", "");  // TX ID
                    html = TEXT_CUT(html, "\"state\":");
                    data[3, num] = html.Substring(0, html.IndexOf(",")).Replace("\"", "");  // 상태(ACCEPTED: )
                    html = TEXT_CUT(html, "\"created_at\":");
                    data[4, num] = html.Substring(0, html.IndexOf(",")).Replace("\"", "");  // 생성시간
                    html = TEXT_CUT(html, "\"done_at\":");
                    data[5, num] = html.Substring(0, html.IndexOf(",")).Replace("\"", "");  // 종료시간
                    html = TEXT_CUT(html, "\"amount\":");
                    data[6, num] = html.Substring(0, html.IndexOf(",")).Replace("\"", "");  // 입금갯수
                    html = TEXT_CUT(html, "\"fee\":");
                    data[7, num] = html.Substring(0, html.IndexOf("}")).Replace("\"", "");  // 수수료
                    num++;
                }
            }
            else data[0, 0] = "error";
            string[,] res = new string[8, num];
            for (int i = 0; i < num; i++) for (int j = 0; j < 8; j++) res[j, i] = data[j, i];
            return res;
        }

        private string[,] BINANCE_REQUEST_입금주소확인(string[,] coin_set)
        {
            int i = 0;
            int j = 0;
            int num = 0;
            string[,] addr = new string[7, coin_set.GetLength(1)];
            for (i = 0; i < coin_set.GetLength(1); i++)
            {
                if (!coin_set[0, i].Contains("error"))
                {
                    var deposit = BINANCE_CLIENT.GetDepositAddress(BINANCE_CONVERT(coin_set[0, i]));
                    if (deposit.Success)
                    {
                        addr[0, num] = coin_set[0, i];
                        addr[1, num] = coin_set[1, i];
                        addr[2, num] = coin_set[2, i];
                        addr[3, num] = coin_set[3, i];
                        addr[4, num] = coin_set[4, i];
                        if (deposit.Data.Address == null)
                        {
                            addr[5, num] = null;
                            addr[6, num] = null;
                        }
                        else
                        {
                            addr[5, num] = deposit.Data.Address;
                            addr[6, num] = deposit.Data.AddressTag;
                            num++;
                        }
                    }
                    else addr[0, num] = "ERROR " + deposit.Error.ToString();
                    DELAY(100);
                }
            }
            string[,] res = new string[7, num];
            num = 0;
            for (i = 0; i < addr.GetLength(1); i++)
            {
                if (addr[5, i] != null)
                {
                    for (j = 0; j < 7; j++) res[j, num] = addr[j, i];
                    num++;
                }
            }
            return res;
        }
        private string[] BINANCE_REQUEST_코인정보(string[] data)
        {
            int i = 0;
            var asset = BINANCE_CLIENT.GetAssetDetails();
            if (asset.Success)
            {
                for (i = 0; i < data.Length; i++)
                {
                    string[] coin = new string[11];
                    int j = 0;
                    while (data[i].Contains("	"))
                    {
                        coin[j++] = data[i].Substring(0, data[i].IndexOf("	"));
                        data[i] = TEXT_CUT(data[i], "	");
                    }
                    coin[j] = data[i];
                    string binance_coin = BINANCE_CONVERT(coin[0]);
                    if (Convert.ToBoolean(asset.Data[binance_coin].DepositStatus) && Convert.ToBoolean(asset.Data[binance_coin].WithdrawStatus))
                    {
                        string trans_fee = asset.Data[binance_coin].WithdrawFee.ToString();
                        string trans_min = asset.Data[binance_coin].MinimalWithdrawAmount.ToString();
                        data[i] = coin[0] + "	" + coin[1] + "	" + trans_fee + "	" + coin[3] + "	" + coin[4] + "	" + coin[5] + "	" + coin[6] + "	" + coin[7] + "	" + trans_min + "	" + coin[9] + "	" + "900";
                    }
                    else data[i] = null;
                }
            }
            return data;
        }
        private string[,] BINANCE_REQUEST_마켓정보(string[,] market)
        {
            int i = 0;
            int j = 0;
            int num = 0;
            string[,] data = new string[5, market.GetLength(1) * 2];
            var exchangeInfo = BINANCE_CLIENT.GetExchangeInfo();
            if (exchangeInfo.Success)
            {
                for (i = 0; i < exchangeInfo.Data.Symbols.Length; i++)
                {
                    for (j = 0; j < market.GetLength(1); j++)
                    {
                        if (exchangeInfo.Data.Symbols[i].Name == market[0, j])
                        {
                            data[0, num] = market[0, j];
                            data[1, num] = exchangeInfo.Data.Symbols[i].PriceFilter.MinPrice.ToString();        // 최소거래가
                            data[2, num] = exchangeInfo.Data.Symbols[i].PriceFilter.TickSize.ToString();        // 호가단위
                            data[3, num] = exchangeInfo.Data.Symbols[i].LotSizeFilter.MinQuantity.ToString();   // 최소거래량
                            data[4, num] = exchangeInfo.Data.Symbols[i].LotSizeFilter.StepSize.ToString();      // 거래량단위
                            num++;
                            break;
                        }
                    }

                    for (j = 0; j < market.GetLength(1); j++)
                    {
                        if (exchangeInfo.Data.Symbols[i].Name == market[1, j])
                        {
                            data[0, num] = market[1, j];
                            data[1, num] = exchangeInfo.Data.Symbols[i].PriceFilter.MinPrice.ToString();        // 최소거래가
                            data[2, num] = exchangeInfo.Data.Symbols[i].PriceFilter.TickSize.ToString();        // 호가단위
                            data[3, num] = exchangeInfo.Data.Symbols[i].LotSizeFilter.MinQuantity.ToString();   // 최소거래량
                            data[4, num] = exchangeInfo.Data.Symbols[i].LotSizeFilter.StepSize.ToString();      // 거래량단위
                            num++;
                            break;
                        }
                    }
                }
            }
            string[,] res = new string[5, num];
            for (i = 0; i < num; i++) for (j = 0; j < 5; j++) res[j, i] = data[j, i];
            return res;
        }
        private string[,] BINANCE_REQUEST_BANK()
        {
            int i = 0;
            int num = 1;
            string[,] data = new string[2, MEMORY_BUFF_SIZE];
            var accountInfo = BINANCE_CLIENT.GetAccountInfo();
            if (accountInfo.Success)
            {
                for (i = 0; i < accountInfo.Data.Balances.Count; i++)
                {
                    if (accountInfo.Data.Balances[i].Asset.ToString() == "USDT")
                    {
                        SetText10(accountInfo.Data.Balances[i].Total.ToString());
                        data[0, 0] = accountInfo.Data.Balances[i].Asset.ToString();
                        data[1, 0] = accountInfo.Data.Balances[i].Total.ToString();
                    }
                    else if (accountInfo.Data.Balances[i].Total > 0)
                    {
                        data[0, num] = BINANCE_CONVERT(accountInfo.Data.Balances[i].Asset.ToString());
                        data[1, num] = accountInfo.Data.Balances[i].Total.ToString();
                        num++;
                    }
                }
            }
            else SetText1(accountInfo.Error + "\r\n");
            string[,] res = new string[2, num];
            for (i = 0; i < num; i++)
            {
                res[0, i] = data[0, i];
                res[1, i] = data[1, i];
            }
            return res;
        }
        private string[] BINANCE_REQUEST_주문(string market, bool buy, decimal amount, decimal price)
        {
            // [0]id, [1]symbol, [2]status, [3]side, [4]price, [5]o_quantity, [6]e_quantity, [7]timeinforce
            string[] data = new string[8];
            SetText29("주문 : " + market + " " + buy + " " + amount + " " + price + "\r\n");
            var orderResult = BINANCE_CLIENT.PlaceOrder(market, (buy) ? OrderSide.Buy : OrderSide.Sell, OrderType.Limit, amount, price: price, timeInForce: TimeInForce.GoodTillCancel);
            if (orderResult.Success)
            {
                data[0] = orderResult.Data.OrderId.ToString();
                data[1] = orderResult.Data.Symbol.ToString();
                data[2] = orderResult.Data.Status.ToString();
                data[3] = orderResult.Data.Side.ToString();
                data[4] = orderResult.Data.Price.ToString();
                data[5] = orderResult.Data.OriginalQuantity.ToString();
                data[6] = orderResult.Data.ExecutedQuantity.ToString();
                data[7] = orderResult.Data.CummulativeQuoteQuantity.ToString();
            }
            else { data[0] = "error"; SetText29("주문ERROR : " + orderResult.Error + "\r\n"); }
            return data;
        }
        private string[] BINANCE_REQUEST_취소(string market, long orderid)
        {
            string[] data = new string[8];
            SetText29("주문취소 : " + market + " " + orderid + "\r\n");
            var cancelResult = BINANCE_CLIENT.CancelOrder(market, orderid);
            if (cancelResult.Success)
            {
                data[0] = cancelResult.Data.OrderId.ToString();
                data[1] = cancelResult.Data.Symbol.ToString();
                data[2] = cancelResult.Data.Status.ToString();
                data[3] = cancelResult.Data.Side.ToString();
                data[4] = cancelResult.Data.Price.ToString();
                data[5] = cancelResult.Data.OriginalQuantity.ToString();
                data[6] = cancelResult.Data.ExecutedQuantity.ToString();
                data[7] = cancelResult.Data.CummulativeQuoteQuantity.ToString();
            }
            else { data[0] = "error"; SetText1("취소ERROR : " + cancelResult.Error + "\r\n"); }
            return data;
        }
        private string[] BINANCE_REQUEST_주문확인(string market, long orderid)
        {
            string[] data = new string[8];
            SetText29("주문확인 : " + market + " " + orderid + "\r\n");
            var myTrades = BINANCE_CLIENT.QueryOrder(market, orderid);
            if (myTrades.Success)
            {
                data[0] = myTrades.Data.OrderId.ToString();
                data[1] = myTrades.Data.Symbol.ToString();
                data[2] = myTrades.Data.Status.ToString();
                data[3] = myTrades.Data.Side.ToString();
                data[4] = myTrades.Data.Price.ToString();
                data[5] = myTrades.Data.OriginalQuantity.ToString();
                data[6] = myTrades.Data.ExecutedQuantity.ToString();
                data[7] = myTrades.Data.CummulativeQuoteQuantity.ToString();
            }
            else { data[0] = "error"; SetText1("확인ERROR : " + myTrades.Error + "\r\n"); }
            return data;
        }
        private string[] BINANCE_REQUEST_코인출금(string coin, decimal amount, string addr, string addr2)
        {
            string[] res = new string[3];
            SetText29("코인출금 : " + coin + " " + amount + " " + addr + " " + addr2 + "\r\n");
            var withdraw = (addr2 != null) ? BINANCE_CLIENT.Withdraw(coin, addr, amount, addressTag: addr2) : BINANCE_CLIENT.Withdraw(coin, addr, amount);
            if (withdraw.Success)
            {
                res[0] = withdraw.Data.Success.ToString();
                res[1] = withdraw.Data.Id;
                res[2] = withdraw.Data.Message;
            }
            else { res[0] = "error"; SetText1("출금ERROR : " + withdraw.Error + "\r\n"); }
            return res;
        }
        private string[] BINANCE_REQUEST_출금조회(string id)
        {
            int i = 0;
            string[] res = new string[7];
            SetText29("출금조회 : " + id + "\r\n");
            var withdrawalHistory = BINANCE_CLIENT.GetWithdrawHistory();
            if (withdrawalHistory.Success)
            {
                for (i = 0; i < withdrawalHistory.Data.List.Count; i++)
                {
                    if (withdrawalHistory.Data.List[i].Id.ToString() == id)
                    {
                        res[0] = withdrawalHistory.Data.List[i].Id;
                        res[1] = withdrawalHistory.Data.List[i].Status.ToString();
                        res[2] = withdrawalHistory.Data.List[i].TransactionId;
                        res[3] = withdrawalHistory.Data.List[i].Asset;
                        res[4] = withdrawalHistory.Data.List[i].Address;
                        res[5] = withdrawalHistory.Data.List[i].Amount.ToString();
                        res[6] = withdrawalHistory.Data.List[i].ApplyTime.ToString();
                        return res;
                    }
                }
            }
            res[0] = "error";
            return res;
        }
        private string[] BINANCE_REQUEST_입금조회(string coin, string txid)
        {
            int i = 0;
            string[] res = new string[6];
            SetText29("입금조회 : " + coin + " " + txid + "\r\n");
            var depositHistory = BINANCE_CLIENT.GetDepositHistory();
            if (depositHistory.Success)
            {
                for (i = 0; i < depositHistory.Data.List.Count; i++)
                {
                    if ((depositHistory.Data.List[i].Asset == BINANCE_CONVERT(coin)) && (depositHistory.Data.List[i].TransactionId.ToString() == txid))
                    {
                        res[0] = depositHistory.Data.List[i].Status.ToString();
                        res[1] = depositHistory.Data.List[i].Asset;
                        res[2] = depositHistory.Data.List[i].TransactionId;
                        res[3] = depositHistory.Data.List[i].Amount.ToString();
                        res[4] = depositHistory.Data.List[i].Address;
                        res[5] = depositHistory.Data.List[i].InsertTime.ToString();
                        return res;
                    }
                }
            }
            res[0] = "error";
            return res;
        }
        private void BINANCE_REQUEST_전체주문취소()
        {
            int i = 0;
            string[] data = new string[8];
            var myTrades = BINANCE_CLIENT.GetOpenOrders();
            if (myTrades.Success)
            {
                for (i = 0; i < myTrades.Data.Length; i++)
                {
                    BINANCE_REQUEST_취소(myTrades.Data[i].Symbol.ToString(), myTrades.Data[i].OrderId);
                    DELAY(120);
                }
            }
        }
        private void BINANCE_REQUEST_전체출금조회()
        {
            int i = 0;
            string[] res = new string[7];
            var withdrawalHistory = BINANCE_CLIENT.GetWithdrawHistory();
            if (withdrawalHistory.Success)
            {
                for (i = 0; i < withdrawalHistory.Data.List.Count; i++)
                {
                    res[0] = withdrawalHistory.Data.List[i].Id;
                    res[1] = withdrawalHistory.Data.List[i].Status.ToString();
                    res[2] = withdrawalHistory.Data.List[i].TransactionId;
                    res[3] = withdrawalHistory.Data.List[i].Asset;
                    res[4] = withdrawalHistory.Data.List[i].Address;
                    res[5] = withdrawalHistory.Data.List[i].Amount.ToString();
                    res[6] = withdrawalHistory.Data.List[i].ApplyTime.ToString();
                    for (int j = 0; j < 7; j++) SetText29(res[j] + "\r\n");
                    SetText29("\r\n");
                }
            }
        }
        private void BINANCE_REQUEST_전체입금조회()
        {
            int i = 0;
            string[] res = new string[6];
            var depositHistory = BINANCE_CLIENT.GetDepositHistory();
            if (depositHistory.Success)
            {
                for (i = 0; i < depositHistory.Data.List.Count; i++)
                {
                    res[0] = depositHistory.Data.List[i].Status.ToString();
                    res[1] = depositHistory.Data.List[i].Asset;
                    res[2] = depositHistory.Data.List[i].TransactionId;
                    res[3] = depositHistory.Data.List[i].Amount.ToString();
                    res[4] = depositHistory.Data.List[i].Address;
                    res[5] = depositHistory.Data.List[i].InsertTime.ToString();
                    for (int j = 0; j < 6; j++) SetText29(res[j] + "\r\n");
                    SetText29("\r\n");
                }
            }
        }

        // THREAD for SORT
        private void THREAD()
        {
            SetText17(DateTime.Now.ToString());
            SetText18(BINANCE_CONN_COUNT.ToString());
            BINANCE_CONN_COUNT = 0;
        }
        private void UPBIT_ORDERBOOK()
        {
            int i = 0;
            int j = 0;
            UPBIT_CLIENT = new WebSocket("wss://api.upbit.com/websocket/v1");
            //UPBIT_CLIENT.OnOpen += (ss, ee) => SetText1("OnOpen:" + ee.ToString() + "\r\n");
            UPBIT_CLIENT.OnError += (ss, ee) => SetText1("OnError:" + ee.Message + "\r\n");
            //UPBIT_CLIENT.OnClose += (ss, ee) => SetText1("Upbit Process Stop " + ee.Reason + " " + ee.Code + "\r\n");
            UPBIT_CLIENT.OnMessage += (ss, ee) =>
            {
                if (ee.IsText)
                {
                    SetText1("IsText:\r\n");
                }
                else if (ee.IsBinary)
                {
                    String data = "";
                    for (i = 0; i < ee.RawData.Length; i++) data += Convert.ToChar(ee.RawData[i]).ToString();
                    data = TEXT_CUT(data, "cd\":\"");
                    String market = data.Substring(0, data.IndexOf("\""));

                    if ((i = MARKET_INDEX(1, market)) < dataGridView1.Rows.Count)
                    {
                        for (j = 0; j < HOGA_NUM; j++)
                        {
                            data = TEXT_CUT(data, "ap\":");
                            UPBIT_HOGA_SET[0, 0, i, j] = Convert.ToDouble(data.Substring(0, data.IndexOf(",")));
                            data = TEXT_CUT(data, "bp\":");
                            UPBIT_HOGA_SET[0, 1, i, j] = Convert.ToDouble(data.Substring(0, data.IndexOf(",")));
                            data = TEXT_CUT(data, "as\":");
                            UPBIT_HOGA_SET[0, 2, i, j] = Convert.ToDouble(data.Substring(0, data.IndexOf(",")));
                            data = TEXT_CUT(data, "bs\":");
                            UPBIT_HOGA_SET[0, 3, i, j] = Convert.ToDouble(data.Substring(0, data.IndexOf("}")));
                        }
                        if (Convert.ToDouble(dataGridView1.Rows[i].Cells[7].Value) < UPBIT_HOGA_SET[0, 0, i, 0]) dataGridView1.Rows[i].Cells[7].Style.ForeColor = C_UP;
                        else if (Convert.ToDouble(dataGridView1.Rows[i].Cells[7].Value) > UPBIT_HOGA_SET[0, 0, i, 0]) dataGridView1.Rows[i].Cells[7].Style.ForeColor = C_DOWN;
                        else dataGridView1.Rows[i].Cells[7].Style.ForeColor = C_CEN;
                        if (Convert.ToDouble(dataGridView1.Rows[i].Cells[8].Value) < UPBIT_HOGA_SET[0, 1, i, 0]) dataGridView1.Rows[i].Cells[8].Style.ForeColor = C_UP;
                        else if (Convert.ToDouble(dataGridView1.Rows[i].Cells[8].Value) > UPBIT_HOGA_SET[0, 1, i, 0]) dataGridView1.Rows[i].Cells[8].Style.ForeColor = C_DOWN;
                        else dataGridView1.Rows[i].Cells[8].Style.ForeColor = C_CEN;
                        dataGridView1.Rows[i].Cells[7].Value = UPBIT_HOGA_SET[0, 0, i, 0].ToString();
                        dataGridView1.Rows[i].Cells[8].Value = UPBIT_HOGA_SET[0, 1, i, 0].ToString();
                    }
                }
            };
        }
        private void UPBIT_ORDERBOOK_BTC()
        {
            int i = 0;
            int j = 0;
            UPBIT_CLIENT_BTC = new WebSocket("wss://api.upbit.com/websocket/v1");
            //UPBIT_CLIENT_BTC.OnOpen += (ss, ee) => SetText1("OnOpen:" + ee.ToString() + "\r\n");
            UPBIT_CLIENT_BTC.OnError += (ss, ee) => SetText1("OnError:" + ee.Message + "\r\n");
            //UPBIT_CLIENT_BTC.OnClose += (ss, ee) => SetText1("Upbit Process Stop " + ee.Reason + " " + ee.Code + "\r\n");
            UPBIT_CLIENT_BTC.OnMessage += (ss, ee) =>
            {
                if (ee.IsText)
                {
                    SetText1("IsText:\r\n");
                }
                else if (ee.IsBinary)
                {
                    String data = "";
                    for (i = 0; i < ee.RawData.Length; i++) data += Convert.ToChar(ee.RawData[i]).ToString();
                    data = TEXT_CUT(data, "cd\":\"");
                    String market = data.Substring(0, data.IndexOf("\""));
                    if ((i = MARKET_INDEX(2, market)) < dataGridView1.Rows.Count)
                    {
                        for (j = 0; j < HOGA_NUM; j++)
                        {
                            data = TEXT_CUT(data, "ap\":");
                            UPBIT_HOGA_SET[1, 0, i, j] = Convert.ToDouble(data.Substring(0, data.IndexOf(",")));
                            data = TEXT_CUT(data, "bp\":");
                            UPBIT_HOGA_SET[1, 1, i, j] = Convert.ToDouble(data.Substring(0, data.IndexOf(",")));
                            data = TEXT_CUT(data, "as\":");
                            UPBIT_HOGA_SET[1, 2, i, j] = Convert.ToDouble(data.Substring(0, data.IndexOf(",")));
                            data = TEXT_CUT(data, "bs\":");
                            UPBIT_HOGA_SET[1, 3, i, j] = Convert.ToDouble(data.Substring(0, data.IndexOf("}")));
                        }
                        if (Convert.ToDouble(dataGridView1.Rows[i].Cells[9].Value) < UPBIT_HOGA_SET[1, 0, i, 0]) dataGridView1.Rows[i].Cells[9].Style.ForeColor = C_UP;
                        else if (Convert.ToDouble(dataGridView1.Rows[i].Cells[9].Value) > UPBIT_HOGA_SET[1, 0, i, 0]) dataGridView1.Rows[i].Cells[9].Style.ForeColor = C_DOWN;
                        else dataGridView1.Rows[i].Cells[9].Style.ForeColor = C_CEN;
                        if (Convert.ToDouble(dataGridView1.Rows[i].Cells[10].Value) < UPBIT_HOGA_SET[1, 1, i, 0]) dataGridView1.Rows[i].Cells[10].Style.ForeColor = C_UP;
                        else if (Convert.ToDouble(dataGridView1.Rows[i].Cells[10].Value) > UPBIT_HOGA_SET[1, 1, i, 0]) dataGridView1.Rows[i].Cells[10].Style.ForeColor = C_DOWN;
                        else dataGridView1.Rows[i].Cells[10].Style.ForeColor = C_CEN;
                        dataGridView1.Rows[i].Cells[9].Value = UPBIT_HOGA_SET[1, 0, i, 0].ToString();
                        dataGridView1.Rows[i].Cells[10].Value = UPBIT_HOGA_SET[1, 1, i, 0].ToString();
                    }
                }
            };
        }
        private void BINANCE_ORDERBOOK()
        {
            while (SERVER)
            {
                DateTime dt = DateTime.Now;
                int i = 0;
                string[,] price = new string[4, dataGridView1.Rows.Count];
                while (BINANCE_CONN_COUNT > 16) DELAY(100);
                string html = API_REQ("https://api.binance.com/api/v3/ticker/bookTicker");
                while (html.Contains("symbol"))
                {
                    html = TEXT_CUT(html, "symbol\":\"");
                    string symbol = html.Substring(0, html.IndexOf("\""));
                    html = TEXT_CUT(html, "bidPrice\":\"");
                    string bp = html.Substring(0, html.IndexOf("\""));
                    html = TEXT_CUT(html, "bidQty\":\"");
                    string bq = html.Substring(0, html.IndexOf("\""));
                    html = TEXT_CUT(html, "askPrice\":\"");
                    string ap = html.Substring(0, html.IndexOf("\""));
                    html = TEXT_CUT(html, "askQty\":\"");
                    string aq = html.Substring(0, html.IndexOf("\""));
                    for (i = 0; i < dataGridView1.Rows.Count; i++)
                    {
                        if ((dataGridView1.Rows[i].Cells[3].Value != null) && (dataGridView1.Rows[i].Cells[3].Value.ToString() == symbol))
                        {
                            price[0, i] = ap;
                            price[1, i] = bp;
                            BINANCE_HOGA_SET[0, 0, i, 0] = Convert.ToDouble(ap);
                            BINANCE_HOGA_SET[0, 1, i, 0] = Convert.ToDouble(bp);
                            BINANCE_HOGA_SET[0, 2, i, 0] = Convert.ToDouble(aq);
                            BINANCE_HOGA_SET[0, 3, i, 0] = Convert.ToDouble(bq);
                        }
                        if ((dataGridView1.Rows[i].Cells[4].Value != null) && (dataGridView1.Rows[i].Cells[4].Value.ToString() == symbol))
                        {
                            price[2, i] = ap;
                            price[3, i] = bp;
                            BINANCE_HOGA_SET[1, 0, i, 0] = Convert.ToDouble(ap);
                            BINANCE_HOGA_SET[1, 1, i, 0] = Convert.ToDouble(bp);
                            BINANCE_HOGA_SET[1, 2, i, 0] = Convert.ToDouble(aq);
                            BINANCE_HOGA_SET[1, 3, i, 0] = Convert.ToDouble(bq);
                        }
                    }
                }
                BINANCE_CONN_COUNT += 4;
                SetGridData1(price, 11, 15);
                MS_DELAY(500, dt);
                if (STATE < 1) STATE = 1;
            }
        }
        private void CHART_UPDATE()
        {
            while (SERVER)
            {
                DateTime dt = DateTime.Now;
                int i = 0;
                int j = 0;
                for (i = 0; i < dataGridView1.Rows.Count; i++)
                {
                    for (j = 0; j < CHART_NUM - 1; j++)
                    {
                        UPBIT_CHART_SET[0, 0, i, j] = UPBIT_CHART_SET[0, 0, i, j + 1];
                        UPBIT_CHART_SET[0, 1, i, j] = UPBIT_CHART_SET[0, 1, i, j + 1];
                        UPBIT_CHART_SET[1, 0, i, j] = UPBIT_CHART_SET[1, 0, i, j + 1];
                        UPBIT_CHART_SET[1, 1, i, j] = UPBIT_CHART_SET[1, 1, i, j + 1];
                        BINANCE_CHART_SET[0, 0, i, j] = BINANCE_CHART_SET[0, 0, i, j + 1];
                        BINANCE_CHART_SET[0, 1, i, j] = BINANCE_CHART_SET[0, 1, i, j + 1];
                        BINANCE_CHART_SET[1, 0, i, j] = BINANCE_CHART_SET[1, 0, i, j + 1];
                        BINANCE_CHART_SET[1, 1, i, j] = BINANCE_CHART_SET[1, 1, i, j + 1];
                    }
                }
                for (i = 0; i < dataGridView1.Rows.Count; i++)
                {
                    UPBIT_CHART_SET[0, 0, i, CHART_NUM - 1] = Convert.ToDouble(dataGridView1.Rows[i].Cells[7].Value);
                    UPBIT_CHART_SET[0, 1, i, CHART_NUM - 1] = Convert.ToDouble(dataGridView1.Rows[i].Cells[8].Value);
                    UPBIT_CHART_SET[1, 0, i, CHART_NUM - 1] = Convert.ToDouble(dataGridView1.Rows[i].Cells[9].Value);
                    UPBIT_CHART_SET[1, 1, i, CHART_NUM - 1] = Convert.ToDouble(dataGridView1.Rows[i].Cells[10].Value);
                    BINANCE_CHART_SET[0, 0, i, CHART_NUM - 1] = Convert.ToDouble(dataGridView1.Rows[i].Cells[11].Value);
                    BINANCE_CHART_SET[0, 1, i, CHART_NUM - 1] = Convert.ToDouble(dataGridView1.Rows[i].Cells[12].Value);
                    BINANCE_CHART_SET[1, 0, i, CHART_NUM - 1] = Convert.ToDouble(dataGridView1.Rows[i].Cells[13].Value);
                    BINANCE_CHART_SET[1, 1, i, CHART_NUM - 1] = Convert.ToDouble(dataGridView1.Rows[i].Cells[14].Value);
                }
                MS_DELAY(500, dt);
            }
        }
        private void SORT_STEP1()
        {
            while (SERVER)
            {
                DateTime dt = DateTime.Now;
                // KRW-COIN-TRANS => USDT or BTC or TRANS KRW or TRANS BTC
                // KRW-BTC-COIN-TRANS => USDT or BTC or TRANS KRW or TRANS BTC
                int i = 0;
                int row_count = dataGridView1.Rows.Count;
                double[,] data_set = new double[8, row_count]; // 업비트내수, 전송USDT, 전송BTC, BTC전송BTC, 바이낸스내수, 전송KRW, 전송BTC, BTC전송BTC
                bool[] upbit_select = new bool[row_count];
                bool[] upbit_output_select = new bool[row_count];
                bool[] binance_select = new bool[row_count];
                bool[] binance_output_select = new bool[row_count];

                // 환율(거래소기준:BTC를 통한 환율)
                double money_krw = Convert.ToDouble(textBox2.Text);
                double[] money_btc = new double[3];
                double[] money_usdt = new double[3];
                money_usdt[1] = (money_krw / Convert.ToDouble(dataGridView1.Rows[0].Cells[7].Value)) * Convert.ToDouble(dataGridView1.Rows[0].Cells[12].Value);
                money_usdt[2] = (money_krw / Convert.ToDouble(dataGridView1.Rows[0].Cells[8].Value)) * Convert.ToDouble(dataGridView1.Rows[0].Cells[11].Value);
                money_usdt[0] = (money_usdt[1] + money_usdt[2]) / 2;
                money_btc[1] = money_krw / Convert.ToDouble(dataGridView1.Rows[0].Cells[7].Value);
                money_btc[2] = money_krw / Convert.ToDouble(dataGridView1.Rows[0].Cells[8].Value);
                money_btc[0] = (money_btc[1] + money_btc[2]) / 2;
                SetText5(money_usdt[1].ToString()); // USDT 구매가
                SetText6(money_usdt[2].ToString()); // USDT 판매가
                SetText7(money_btc[1].ToString()); // BTC 구매가
                SetText8(money_btc[2].ToString()); // BTC 판매가
                SetText32(Math.Round(Convert.ToDouble(textBox2.Text) / ((money_usdt[1] + money_usdt[2]) / 2), 2).ToString()); // 원USDT환율
                double usdt = money_usdt[0];
                double btc = money_btc[0];
                double btc_binance_bid = Convert.ToDouble(dataGridView1.Rows[0].Cells[12].Value); // binance usdtbtc bid
                double btc_binance_ask = Convert.ToDouble(dataGridView1.Rows[0].Cells[11].Value); // binance usdtbtc ask
                double btc_upbit_bid = Convert.ToDouble(dataGridView1.Rows[0].Cells[8].Value); // upbit usdtbtc bid

                // 업비트
                for (i = 0; i < row_count; i++)
                {
                    double coin_amount = 0;
                    double[] buy0 = new double[2];
                    double[] buy1 = new double[2];
                    double[] buy2 = new double[2];
                    double[] sell_money = new double[2]; // USDT, BTC
                    var ukm = dataGridView1.Rows[i].Cells[1].Value; // upbit krw market
                    var ubm = dataGridView1.Rows[i].Cells[2].Value; // upbit btc market
                    var bum = dataGridView1.Rows[i].Cells[3].Value; // binance usdt market
                    var bbm = dataGridView1.Rows[i].Cells[4].Value; // binance btc market
                    if (ukm != null) buy0 = UPBIT_BUY(money_krw, HOGA_NUM, ukm.ToString(), i);                                                                      // KRW-COIN(UPBIT)
                    if (ubm != null) buy1 = UPBIT_BUY(UPBIT_BUY(money_krw, HOGA_NUM, "KRW-BTC", 0)[1], HOGA_NUM, ubm.ToString(), i);                                // KRW-BTC-COIN(UPBIT)
                    if ((ubm != null) && (bbm != null)) buy2 = UPBIT_BUY(btc, HOGA_NUM, ubm.ToString(), i);                                                         // BTC-COIN(UPBIT)
                    upbit_select[i] = (buy0[1] < buy1[1]);                                                                                                          // KRW-BTC-COIN(true), KRW-COIN(false)
                    coin_amount = (upbit_select[i]) ? buy1[1] : buy0[1];
                    if ((ukm != null) && (ubm != null))
                    {
                        if (upbit_select[i]) sell_money = UPBIT_SELL(coin_amount, HOGA_NUM, ukm.ToString(), i, 0);
                        else sell_money = UPBIT_SELL(UPBIT_SELL(coin_amount, HOGA_NUM, ubm.ToString(), i, 0)[1], HOGA_NUM, "KRW-BTC", 0, 0);
                        if (sell_money[0] == 0) data_set[0, i] = sell_money[1];
                    } else data_set[0, i] = 0; // 내수
                    data_set[2, i] = (bbm != null) ? coin_amount * Convert.ToDouble(dataGridView1.Rows[i].Cells[14].Value) * (1 - BINANCE_TRADE_FEE) : 0;           // COIN-BTC(BINANCE)
                    double res_usdt = (bum != null) ? coin_amount * Convert.ToDouble(dataGridView1.Rows[i].Cells[12].Value) * (1 - BINANCE_TRADE_FEE) : 0;          // COIN-USDT(BINANCE)
                    double res_btc_usdt = data_set[2, i] * btc_binance_bid * (1 - BINANCE_TRADE_FEE);                                                               // COIN-BTC-USDT(BINANCE)
                    upbit_output_select[i] = (res_usdt < res_btc_usdt);                                                                                             // COIN-BTC-USDT(true), COIN-USDT(false)
                    data_set[1, i] = (upbit_output_select[i]) ? res_btc_usdt : res_usdt;                                                                            // COIN-USDT(BINANCE)
                    data_set[3, i] = ((ubm != null) && (bbm != null) && (buy2[0] == 0)) ? buy2[1] * Convert.ToDouble(dataGridView1.Rows[i].Cells[14].Value) * (1 - BINANCE_TRADE_FEE) : 0; // BTC-COIN-BTC(BINANCE)
                }

                // 바이낸스
                for (i = 0; i < row_count; i++)
                {
                    double coin_amount = 0;
                    double[] buy0 = new double[2];
                    double[] buy1 = new double[2];
                    double[] buy2 = new double[2];
                    var ukm = dataGridView1.Rows[i].Cells[1].Value; // upbit krw market
                    var ubm = dataGridView1.Rows[i].Cells[2].Value; // upbit btc market
                    var bum = dataGridView1.Rows[i].Cells[3].Value; // binance usdt market
                    var bbm = dataGridView1.Rows[i].Cells[4].Value; // binance btc market
                    if (bum != null) buy0[1] = (usdt / BINANCE_HOGA_SET[0, 0, i, 0]) * (1 - BINANCE_TRADE_FEE);                                                 // USDT-COIN(BINANCE)
                    if (bbm != null) buy1[1] = ((usdt / btc_binance_ask) / BINANCE_HOGA_SET[1, 0, i, 0]) * (1 - BINANCE_TRADE_FEE) * (1 - BINANCE_TRADE_FEE);   // USDT-BTC-COIN(BINANCE)
                    if ((ubm != null) && (bbm != null)) buy2[1] = (btc / BINANCE_HOGA_SET[1, 0, i, 0]) * (1 - BINANCE_TRADE_FEE);                               // BTC-COIN(BINANCE)
                    binance_select[i] = (buy0[1] < buy1[1]);                                                                                                    // USDT-BTC-COIN(true), USDT-COIN(false)
                    coin_amount = (binance_select[i]) ? buy1[1] : buy0[1];
                    if ((bum != null) && (bbm != null))
                    {
                        if (binance_select[i]) data_set[4, i] = coin_amount * BINANCE_HOGA_SET[0, 1, i, 0] * (1 - BINANCE_TRADE_FEE);
                        else data_set[4, i] = coin_amount * btc_binance_bid * BINANCE_HOGA_SET[1, 1, i, 0] * (1 - BINANCE_TRADE_FEE) * (1 - BINANCE_TRADE_FEE);
                    } else data_set[4, i] = 0; // 내수
                    data_set[6, i] = (ubm != null) ? coin_amount * Convert.ToDouble(dataGridView1.Rows[i].Cells[10].Value) * (1 - UPBIT_TRADE_FEE) : 0;         // COIN-BTC(UPBIT)
                    double res_krw = (ukm != null) ? coin_amount * Convert.ToDouble(dataGridView1.Rows[i].Cells[8].Value) * (1 - UPBIT_KRW_FEE) : 0;            // COIN-KRW(UPBIT)
                    double res_btc_krw = data_set[6, i] * btc_upbit_bid * (1 - UPBIT_TRADE_FEE);                                                                // COIN-BTC-KRW(UPBIT)
                    binance_output_select[i] = (res_krw < res_btc_krw);                                                                                         // COIN-BTC-KRW(true), COIN-KRW(false)
                    data_set[5, i] = (binance_output_select[i]) ? res_btc_krw : res_krw;                                                                        // COIN_KRW(UPBIT)
                    data_set[7, i] = ((ubm != null) && (bbm != null) && (buy0[0] == 0)) ? (buy0[1] * Convert.ToDouble(dataGridView1.Rows[i].Cells[10].Value)) * (1 - UPBIT_TRADE_FEE) : 0; // BTC-COIN-BTC(UPBIT)
                }

                // MAX SORT
                int[] select_set = BEST_SELECT(data_set, upbit_select, upbit_output_select, binance_select, binance_output_select);
                CellGridData1(data_set, 15, 23, upbit_select, binance_select, select_set);
                if (!SERVER) break; else MS_DELAY(500, dt);
                if (STATE < 2) STATE = 2;
            }
        }
        private void SORT_STEP2()
        {
            while (SERVER)
            {
                DateTime dt = DateTime.Now;
                int i = 0;
                double krw_money = Convert.ToDouble(textBox9.Text.Replace(",", ""));
                double usdt_money = Math.Round(Convert.ToDouble(textBox10.Text.Replace(",", "")) * (Convert.ToDouble(textBox2.Text.Replace(",", "")) / Convert.ToDouble(textBox5.Text.Replace(",", ""))), 1);
                double upbit_btc = Convert.ToDouble(textBox14.Text) * Convert.ToDouble(dataGridView1.Rows[0].Cells[8].Value);
                double binance_btc = Convert.ToDouble(textBox15.Text) * Convert.ToDouble(dataGridView1.Rows[0].Cells[8].Value);
                
                double coin1 = 0;
                double coin2 = 0;
                for (i = 0; i < dataGridView3.Rows.Count; i++)
                {
                    if ((dataGridView3.Rows[i].Cells[4].Value != null) && (dataGridView3.Rows[i].Cells[5].Value != null))
                        try { coin1 += COIN_TO_MONEY(dataGridView3.Rows[i].Cells[4].Value.ToString(), Convert.ToDouble(dataGridView3.Rows[i].Cells[5].Value.ToString())); } catch { }
                    if ((dataGridView3.Rows[i].Cells[6].Value != null) && (dataGridView3.Rows[i].Cells[7].Value != null))
                        try { coin1 += COIN_TO_MONEY(dataGridView3.Rows[i].Cells[7].Value.ToString(), Convert.ToDouble(dataGridView3.Rows[i].Cells[6].Value.ToString())); } catch { }
                }
                for (i = 0; i < dataGridView4.Rows.Count; i++)
                {
                    if ((dataGridView4.Rows[i].Cells[4].Value != null) && (dataGridView4.Rows[i].Cells[5].Value != null))
                        try { coin2 += COIN_TO_MONEY(dataGridView4.Rows[i].Cells[4].Value.ToString(), Convert.ToDouble(dataGridView4.Rows[i].Cells[5].Value.ToString())); } catch { }
                    if ((dataGridView4.Rows[i].Cells[6].Value != null) && (dataGridView4.Rows[i].Cells[7].Value != null))
                        try { coin2 += COIN_TO_MONEY(dataGridView4.Rows[i].Cells[7].Value.ToString(), Convert.ToDouble(dataGridView4.Rows[i].Cells[6].Value.ToString())); } catch { }
                }
                
                SetText11(MONEY_POINT(Math.Round(krw_money + usdt_money + coin1 + coin2 + upbit_btc + binance_btc).ToString())); /// 그리드3, 4의 보유코인들을 합계에 포함!!!
                SetText12(MONEY_POINT(Math.Round(coin1).ToString()));
                SetText13(MONEY_POINT(Math.Round(coin2).ToString()));
                SetText30(MONEY_POINT(Math.Round(krw_money + Convert.ToDouble(textBox12.Text.Replace(",", "")) + upbit_btc).ToString()));
                SetText31(MONEY_POINT(Math.Round(usdt_money + Convert.ToDouble(textBox13.Text.Replace(",", "")) + binance_btc).ToString()));
                if (!SERVER) break; else MS_DELAY(500, dt);
                if (STATE < 3) STATE = 3;
            }
        }
        
        // 공용
        private void 수익률(bool upbit, int sel, string[] data)
        {
            // data : [0]상태, [1]구매마켓, [2]판매마켓, [3]원금, [4]보유코인, [5]보유갯수, [6]소비갯수, [7]소비코인, [8]기대, [9]수익, [10]시간, [11]UUID(TXID)
            double money = 0;
            double money1 = 0;
            double money2 = 0;
            double base_money = 0;
            double per = 0;
            int index1 = GRID_ROW_INDEX(dataGridView1, data[4], 0);
            int index2 = GRID_ROW_INDEX(dataGridView1, data[7], 0);
            if ((data[1] != null) && (data[2] != null) && (data[3] != null) && (data[1] != "") && (data[2] != "") && (data[3] != ""))
            {
                if ((data[1].Contains("-")) && (data[2].Contains("-")))
                {
                    // upbit-upbit(krw)
                    base_money = Convert.ToDouble(data[3]);
                    if (index1 < dataGridView1.RowCount)
                    {
                        if ((dataGridView1.Rows[index1].Cells[1].Value != null) && (dataGridView1.Rows[index1].Cells[1].Value.ToString() != ""))
                            money1 = Convert.ToDouble(data[5]) * Convert.ToDouble(dataGridView1.Rows[index1].Cells[8].Value) * (1 - UPBIT_KRW_FEE);
                        else if ((dataGridView1.Rows[index1].Cells[2].Value != null) && (dataGridView1.Rows[index1].Cells[2].Value.ToString() != ""))
                        {
                            money1 = Convert.ToDouble(data[5]) * Convert.ToDouble(dataGridView1.Rows[index1].Cells[10].Value) * (1 - UPBIT_TRADE_FEE);
                            money1 = money1 * Convert.ToDouble(dataGridView1.Rows[0].Cells[8].Value) * (1 - UPBIT_KRW_FEE);
                        }
                    }
                    if (index2 < dataGridView1.RowCount)
                    {
                        if ((dataGridView1.Rows[index2].Cells[1].Value != null) && (dataGridView1.Rows[index2].Cells[1].Value.ToString() != ""))
                            money2 = Convert.ToDouble(data[6]) * Convert.ToDouble(dataGridView1.Rows[index2].Cells[8].Value) * (1 - UPBIT_KRW_FEE);
                        else if ((dataGridView1.Rows[index2].Cells[2].Value != null) && (dataGridView1.Rows[index2].Cells[2].Value.ToString() != ""))
                        {
                            money2 = Convert.ToDouble(data[6]) * Convert.ToDouble(dataGridView1.Rows[index2].Cells[10].Value) * (1 - UPBIT_TRADE_FEE);
                            money2 = money2 * Convert.ToDouble(dataGridView1.Rows[0].Cells[8].Value) * (1 - UPBIT_KRW_FEE);
                        }
                    }
                    money = money1 + money2;
                    per = (money - base_money) * 100 / base_money;
                    per = Math.Round(per, 2);
                    SetGridData3(per.ToString(), sel, 9);
                }
                else if ((!data[1].Contains("-")) && (!data[2].Contains("-")))
                {
                    // binance-binance(usdt)
                    base_money = Convert.ToDouble(data[3]);
                    if (index1 < dataGridView1.RowCount)
                    {
                        if ((dataGridView1.Rows[index1].Cells[3].Value != null) && (dataGridView1.Rows[index1].Cells[3].Value.ToString() != ""))
                            money1 = Convert.ToDouble(data[5]) * Convert.ToDouble(dataGridView1.Rows[index1].Cells[12].Value) * (1 - BINANCE_TRADE_FEE);
                        else if ((dataGridView1.Rows[index1].Cells[4].Value != null) && (dataGridView1.Rows[index1].Cells[4].Value.ToString() != ""))
                        {
                            money1 = Convert.ToDouble(data[5]) * Convert.ToDouble(dataGridView1.Rows[index1].Cells[14].Value) * (1 - BINANCE_TRADE_FEE);
                            money1 = money1 * Convert.ToDouble(dataGridView1.Rows[0].Cells[12].Value) * (1 - BINANCE_TRADE_FEE);
                        }
                    }
                    if (index2 < dataGridView1.RowCount)
                    {
                        if ((dataGridView1.Rows[index2].Cells[3].Value != null) && (dataGridView1.Rows[index2].Cells[3].Value.ToString() != ""))
                            money2 = Convert.ToDouble(data[6]) * Convert.ToDouble(dataGridView1.Rows[index2].Cells[12].Value) * (1 - BINANCE_TRADE_FEE);
                        else if ((dataGridView1.Rows[index2].Cells[4].Value != null) && (dataGridView1.Rows[index2].Cells[4].Value.ToString() != ""))
                        {
                            money2 = Convert.ToDouble(data[6]) * Convert.ToDouble(dataGridView1.Rows[index2].Cells[14].Value) * (1 - BINANCE_TRADE_FEE);
                            money2 = money2 * Convert.ToDouble(dataGridView1.Rows[0].Cells[12].Value) * (1 - BINANCE_TRADE_FEE);
                        }
                    }
                    money = money1 + money2;
                    per = (money - base_money) * 100 / base_money;
                    per = Math.Round(per, 2);
                    SetGridData4(per.ToString(), sel, 9);
                }
                else if ((data[1].Contains("-")) && (!data[2].Contains("-")))
                {
                    // upbit-binance(usdt)
                    base_money = Convert.ToDouble(data[3]) / Convert.ToDouble(textBox32.Text);
                    if (index1 < dataGridView1.RowCount)
                    {
                        if ((dataGridView1.Rows[index1].Cells[3].Value != null) && (dataGridView1.Rows[index1].Cells[3].Value.ToString() != ""))
                            money1 = Convert.ToDouble(data[5]) * Convert.ToDouble(dataGridView1.Rows[index1].Cells[12].Value) * (1 - BINANCE_TRADE_FEE);
                        else if ((dataGridView1.Rows[index1].Cells[4].Value != null) && (dataGridView1.Rows[index1].Cells[4].Value.ToString() != ""))
                        {
                            money1 = Convert.ToDouble(data[5]) * Convert.ToDouble(dataGridView1.Rows[index1].Cells[14].Value) * (1 - BINANCE_TRADE_FEE);
                            money1 = money1 * Convert.ToDouble(dataGridView1.Rows[0].Cells[12].Value) * (1 - BINANCE_TRADE_FEE);
                        }
                    }
                    if (index2 < dataGridView1.RowCount)
                    {
                        if ((dataGridView1.Rows[index2].Cells[3].Value != null) && (dataGridView1.Rows[index2].Cells[3].Value.ToString() != ""))
                            money2 = Convert.ToDouble(data[6]) * Convert.ToDouble(dataGridView1.Rows[index2].Cells[12].Value) * (1 - BINANCE_TRADE_FEE);
                        else if ((dataGridView1.Rows[index2].Cells[4].Value != null) && (dataGridView1.Rows[index2].Cells[4].Value.ToString() != ""))
                        {
                            money2 = Convert.ToDouble(data[6]) * Convert.ToDouble(dataGridView1.Rows[index2].Cells[14].Value) * (1 - BINANCE_TRADE_FEE);
                            money2 = money2 * Convert.ToDouble(dataGridView1.Rows[0].Cells[12].Value) * (1 - BINANCE_TRADE_FEE);
                        }
                    }
                    money = money1 + money2;
                    per = (money - base_money) * 100 / base_money;
                    per = Math.Round(per, 2);
                    if (upbit)  SetGridData3(per.ToString(), sel, 9);
                    else SetGridData4(per.ToString(), sel, 9);
                }
                else if ((!data[1].Contains("-")) && (data[2].Contains("-")))
                {
                    // binance-upbit(krw)
                    base_money = Convert.ToDouble(data[3]) * Convert.ToDouble(textBox32.Text);
                    if (index1 < dataGridView1.RowCount)
                    {
                        if ((dataGridView1.Rows[index1].Cells[1].Value != null) && (dataGridView1.Rows[index1].Cells[1].Value.ToString() != ""))
                            money1 = Convert.ToDouble(data[5]) * Convert.ToDouble(dataGridView1.Rows[index1].Cells[8].Value) * (1 - UPBIT_KRW_FEE);
                        else if ((dataGridView1.Rows[index1].Cells[2].Value != null) && (dataGridView1.Rows[index1].Cells[2].Value.ToString() != ""))
                        {
                            money1 = Convert.ToDouble(data[5]) * Convert.ToDouble(dataGridView1.Rows[index1].Cells[10].Value) * (1 - UPBIT_TRADE_FEE);
                            money1 = money1 * Convert.ToDouble(dataGridView1.Rows[0].Cells[8].Value) * (1 - UPBIT_KRW_FEE);
                        }
                    }
                    if (index2 < dataGridView1.RowCount)
                    {
                        if ((dataGridView1.Rows[index2].Cells[1].Value != null) && (dataGridView1.Rows[index2].Cells[1].Value.ToString() != ""))
                            money2 = Convert.ToDouble(data[6]) * Convert.ToDouble(dataGridView1.Rows[index2].Cells[8].Value) * (1 - UPBIT_KRW_FEE);
                        else if ((dataGridView1.Rows[index2].Cells[2].Value != null) && (dataGridView1.Rows[index2].Cells[2].Value.ToString() != ""))
                        {
                            money2 = Convert.ToDouble(data[6]) * Convert.ToDouble(dataGridView1.Rows[index2].Cells[10].Value) * (1 - UPBIT_TRADE_FEE);
                            money2 = money2 * Convert.ToDouble(dataGridView1.Rows[0].Cells[8].Value) * (1 - UPBIT_KRW_FEE);
                        }
                    }
                    money = money1 + money2;
                    per = (money - base_money) * 100 / base_money;
                    per = Math.Round(per, 2);
                    if (upbit) SetGridData3(per.ToString(), sel, 9);
                    else SetGridData4(per.ToString(), sel, 9);
                }
            }
        }

        // THREAD for UPBIT
        private void UPBIT_REAL_TRADE()
        {
            while (SORT)
            {
                DateTime dt = DateTime.Now;

                if ((dataGridView3.RowCount == 0) && (UPBIT_BANK_COUNTER > 600)) { UPBIT_BANK_CHK(); UPBIT_BANK_COUNTER = 0; }
                else UPBIT_BANK_COUNTER++;
                UPBIT_BOU();                                    // 보유코인경로설정 : KRW or USDT
                UPBIT_TRADE_PROCESS();                          // 거래목록처리
                UPBIT_TRADE_REGISTER();                         // GRID2에서 새로운 거래등록

                MS_DELAY(1000, dt);
            }
        }
        private string[] UPBIT_경로(string coin, double amount)
        {
            int i = 0;
            double[] sell = new double[2];
            string[] res = new string[4];
            for (i = 0; i < dataGridView1.RowCount; i++)
            {
                if (dataGridView1.Rows[i].Cells[0].Value.ToString() == coin)
                {
                    // UPBIT
                    if ((dataGridView1.Rows[i].Cells[1].Value != null) && (dataGridView1.Rows[i].Cells[1].Value.ToString() != ""))
                    {
                        res[2] = dataGridView1.Rows[i].Cells[1].Value.ToString();
                        sell = UPBIT_SELL(amount, HOGA_NUM, res[2], i, 0);
                        if (sell[0] == 0) res[0] = sell[1].ToString();
                        else res[0] = "0";
                    }
                    else if ((dataGridView1.Rows[i].Cells[2].Value != null) && (dataGridView1.Rows[i].Cells[2].Value.ToString() != ""))
                    {
                        res[2] = dataGridView1.Rows[i].Cells[2].Value.ToString();
                        sell = UPBIT_SELL(amount, HOGA_NUM, res[2], i, 0);
                        if (sell[0] == 0) sell = UPBIT_SELL(sell[1], HOGA_NUM, "KRW-BTC", 0, 0);
                        if (sell[0] == 0) res[0] = sell[1].ToString();
                        if (sell[0] != 0) res[0] = "0";
                    }

                    // BINANCE
                    if ((dataGridView1.Rows[i].Cells[3].Value != null) && (dataGridView1.Rows[i].Cells[3].Value.ToString() != ""))
                    {
                        res[3] = dataGridView1.Rows[i].Cells[3].Value.ToString();
                        sell = BINANCE_SELL(BINANCE_ORDERBOOK_SINGLE(res[3]), amount, HOGA_NUM, 0);
                        if (sell[0] == 0) res[1] = sell[1].ToString();
                        else res[1] = "0";
                    }
                    else if ((dataGridView1.Rows[i].Cells[4].Value != null) && (dataGridView1.Rows[i].Cells[4].Value.ToString() != ""))
                    {
                        res[3] = dataGridView1.Rows[i].Cells[4].Value.ToString();
                        sell = BINANCE_SELL(BINANCE_ORDERBOOK_SINGLE(res[3]), amount, HOGA_NUM, 0);
                        if (sell[0] == 0) sell = BINANCE_SELL(BINANCE_ORDERBOOK_SINGLE("BTCUSDT"), sell[1], HOGA_NUM, 0);
                        if (sell[0] == 0) res[1] = sell[1].ToString();
                        if (sell[0] != 0) res[1] = "0";
                    }
                    break;
                }
            }
            return res;
        }
        private void UPBIT_BOU()
        {
            int i = 0;
            string coin = null;
            double amount = 0;
            double krwusdt = Convert.ToDouble(textBox32.Text);
            for (i = 0; i < dataGridView3.RowCount; i++)
            {
                if ((dataGridView3.Rows[i].Cells[0].Value != null) && (dataGridView3.Rows[i].Cells[0].Value.ToString() == "보유"))
                {
                    coin = dataGridView3.Rows[i].Cells[4].Value.ToString();
                    amount = Convert.ToDouble(dataGridView3.Rows[i].Cells[5].Value);

                    string[] path = UPBIT_경로(coin, amount);
                    double krw_money = Convert.ToDouble(path[0]);
                    double usdt_money = Convert.ToDouble(path[1]);
                    int index = GRID_ROW_INDEX(dataGridView9, coin, 0);
                    bool trans = (dataGridView9.Rows[index].Cells[1].Value.ToString() != "error") && (dataGridView9.Rows[index].Cells[2].Value.ToString() != "error");
                    if ((krw_money > 50000) && (krw_money * 1.002 < usdt_money * krwusdt) && trans)
                    {
                        string[] data = new string[12];
                        data[0] = "전송";
                        data[1] = path[2];
                        data[2] = path[3];
                        data[3] = krw_money.ToString();
                        data[4] = coin;
                        data[5] = (amount - Convert.ToDouble(dataGridView9.Rows[index].Cells[1].Value)).ToString();
                        data[6] = "0";
                        data[7] = "";
                        data[11] = "";
                        LineGridData3(data, i);
                    }
                    else if (amount < Convert.ToDouble(dataGridView9.Rows[index].Cells[7].Value)) RemoveGridData3(i);
                    else
                    {
                        string[] data = new string[12];
                        data[0] = path[2].Contains("KRW") ? "판매" : "비투";
                        data[1] = path[2];
                        data[2] = path[2];
                        data[3] = krw_money.ToString();
                        data[4] = coin;
                        data[5] = amount.ToString();
                        data[6] = "0";
                        data[7] = path[2].Contains("KRW") ? "KRW" : "BTC";
                        data[11] = "";
                        LineGridData3(data, i);
                    }
                    DELAY(200);
                }
            }
        }
        private void UPBIT_TRADE_PROCESS()
        {
            // data : [0]상태, [1]구매마켓, [2]판매마켓, [3]원금, [4]보유코인, [5]보유갯수, [6]소비갯수, [7]소비코인, [8]기대, [9]수익, [10]시간, [11]UUID(TXID)
            // upbit_trade_chk: [0]UUID, [1]개당가격, [2]상태, [3]마켓, [4]남은갯수, [5]지불된수수료, [6]체결갯수
            int i = 0;
            int j = 0;
            for (i = 0; i < dataGridView3.Rows.Count; i++)
            {
                string[] data = GRID_DATA(dataGridView3, i);
                string coin = data[1].Replace("KRW-", "").Replace("BTC-", "");
                double reg_amount = 0;
                for (j = 0; j < dataGridView3.Rows.Count; j++) if (coin == dataGridView3.Rows[j].Cells[4].Value.ToString()) reg_amount += (i == j) ? 0 : Convert.ToDouble(dataGridView3.Rows[j].Cells[5].Value);
                switch (data[0])
                {
                    case "대기": UPBIT_대기(i, data, reg_amount); break;
                    case "비트": UPBIT_비트(i, data, reg_amount); break;
                    case "구매": UPBIT_구매(i, data, reg_amount); break;
                    case "전송": UPBIT_전송(i, data); break;
                    case "입금": UPBIT_입금(i, data); break;
                    case "비투": UPBIT_비투(i, data); break;
                    case "판매": UPBIT_판매(i, data); break;
                    case "종료": UPBIT_종료(i, data); break;
                }
            }
            for (i = 0; i < dataGridView3.Rows.Count; i++)
            {
                string[] data = GRID_DATA(dataGridView3, i);
                if (data[0] == "제거") RemoveGridData3(i);
                else 수익률(true, i, data);
            }
        }
        private void UPBIT_TRADE_REGISTER()
        {
            int i = 0;
            int j = 0;
            int run = 0;
            int count = 0;
            int index = 0;
            int binance_connect_count = 1;
            int[] best_index = new int[2];
            string[] order_set = new string[10];
            string[,,] max_set = new string[8, 4, SORT_NUM];
            double max = 0;
            double[,] hoga_set = new double[4, HOGA_NUM];
            double[,] binance_btc_hoga = BINANCE_ORDERBOOK_SINGLE("BTCUSDT");
            binance_connect_count++;
            for (i = 0; i < SORT_NUM; i++)
                if (Convert.ToDouble(textBox6.Text) < Convert.ToDouble(GRID1[0, i])) { count++; for (j = 0; j < 4; j++) max_set[1, j, i] = GRID1[j, i]; }
            string[,] res = new string[dataGridView2.ColumnCount, count];

            index = 1; max = RATE_THREASHOLD;
            for (i = 0; i < SORT_NUM; i++)
            {
                if ((max_set[index, 1, i] != null) && (max_set[index, 3, i] != null))
                {
                    bool chk = true;
                    for (j = 0; j < dataGridView3.Rows.Count; j++)
                        if ((dataGridView3.Rows[j].Cells[0].Value != null) && (dataGridView3.Rows[j].Cells[1].Value != null))
                            if (((dataGridView3.Rows[j].Cells[0].Value.ToString() == "대기") || (dataGridView3.Rows[j].Cells[0].Value.ToString() == "구매") || (dataGridView3.Rows[j].Cells[0].Value.ToString() == "비트")) && (dataGridView3.Rows[j].Cells[1].Value.ToString() == max_set[index, 1, i])) chk = false;
                    if (chk)
                    {
                        res[0, run] = max_set[index, 1, i]; res[dataGridView2.ColumnCount - 1, run] = max_set[index, 3, i];
                        double reg_amount = 0;
                        int max_set_index = Convert.ToInt32(max_set[index, 2, i]);
                        reg_amount += AMOUNT_CHK(dataGridView3, dataGridView1.Rows[max_set_index].Cells[0].Value.ToString());
                        reg_amount += AMOUNT_CHK(dataGridView4, dataGridView1.Rows[max_set_index].Cells[0].Value.ToString());
                        hoga_set = BINANCE_ORDERBOOK_SINGLE(max_set[index, 3, i]); binance_connect_count++;
                        for (j = 1; j < dataGridView2.ColumnCount - 1; j++)
                        {
                            double money = Convert.ToDouble(dataGridView2.Columns[j].HeaderText.Replace("만", "")) * 10000;
                            string base_coin = max_set[index, 1, i].Substring(0, max_set[index, 1, i].IndexOf("-"));
                            res[j, run] = UPBIT_BENEFIT_CHK(money, money, max_set[index, 1, i], max_set[index, 3, i], base_coin, 0, binance_btc_hoga, hoga_set, reg_amount).ToString();
                            if (max < Convert.ToDouble(res[j, run])) { max = Convert.ToDouble(res[j, run]); best_index[0] = i; best_index[1] = j; }
                        }
                        run++;
                    }
                }
            }
            if ((SORT) && (max > RATE_THREASHOLD))
            {
                order_set[0] = "대기";
                order_set[1] = max_set[index, 1, best_index[0]];
                order_set[2] = max_set[index, 3, best_index[0]];
                order_set[3] = (Convert.ToDouble(dataGridView2.Columns[best_index[1]].HeaderText.Replace("만", "")) * 10000).ToString();
                order_set[4] = (max_set[index, 1, best_index[0]].Contains("BTC")) ? "BTC" : max_set[index, 1, best_index[0]].Replace("KRW-", "").Replace("BTC-", "");
                order_set[5] = "0";
                order_set[6] = order_set[3];
                order_set[7] = "KRW";
                order_set[8] = max.ToString();
                order_set[9] = "0";
                AddGridData3(order_set, index);
            }

            if (run > 0) SetGridData2(res);
            DELAY(binance_connect_count * 100);
        }
        private void UPBIT_대기(int sel, string[] data, double reg_amount)
        {
            int i = 0;
            bool chk = false;
            bool buy_market_krw = (data[1].Contains("KRW")) ? true : false;
            string coin = data[1].Replace("KRW-", "").Replace("BTC-", "");
            double krw = Convert.ToDouble(textBox9.Text.Replace(",", ""));
            for (i = 0; i < dataGridView3.RowCount; i++)
            {
                if (sel != i)
                {
                    if (data[1] == dataGridView3.Rows[i].Cells[1].Value.ToString()) chk = true;
                    if ((dataGridView3.Rows[i].Cells[7].Value != null) && (dataGridView3.Rows[i].Cells[7].Value.ToString() == "KRW")) krw -= Convert.ToDouble(dataGridView3.Rows[i].Cells[6].Value); // 사용가능 KRW
                }
            }
            krw = (Convert.ToDouble(data[6]) < krw) ? Convert.ToDouble(data[6]) : krw;
            int index = GRID_ROW_INDEX(dataGridView9, coin, 0);
            double trans_speed = Convert.ToDouble(dataGridView9.Rows[index].Cells[9].Value);
            double krw_need = (trans_speed == 0) ? 100000 : krw;
            bool trans = (dataGridView9.Rows[index].Cells[1].Value.ToString() != "error") && (dataGridView9.Rows[index].Cells[2].Value.ToString() != "error");
            if ((reg_amount != 0) && (trans_speed > 3600)) { data[0] = "제거"; LineGridData3(data, sel); } // 중복거래있고 전송시간 60분 이상일경우 포기
            else if ((trans_speed == 0) && chk) { data[0] = "제거"; LineGridData3(data, sel); } // 중복거래있고 전송시간 모를경우 포기
            else if (trans) // 거래가능
            {
                data[8] = UPBIT_BENEFIT_CHK(krw, krw, data[1], data[2], data[4], Convert.ToDouble(data[5]), BINANCE_ORDERBOOK_SINGLE("BTCUSDT"), BINANCE_ORDERBOOK_SINGLE(data[2]), reg_amount).ToString();
                if (Convert.ToDouble(data[8]) > RATE_THREASHOLD)
                {
                    data[0] = (buy_market_krw) ? "구매" : "비트";
                    data[3] = krw_need.ToString();
                    data[4] = (buy_market_krw) ? coin : "BTC";
                    data[5] = "0";
                    data[6] = krw_need.ToString();
                    data[7] = "KRW";
                    LineGridData3(data, sel);
                }
                else { data[0] = "제거"; LineGridData3(data, sel); }
                DELAY(200);
            }
            else { data[0] = "제거"; LineGridData3(data, sel); }
        }
        private void UPBIT_비트(int sel, string[] data, double reg_amount)
        {
            // data : [0]상태, [1]구매마켓, [2]판매마켓, [3]원금, [4]보유코인, [5]보유갯수, [6]소비갯수, [7]소비코인, [8]기대, [9]수익, [10]시간, [11]UUID(TXID)
            double krw = Convert.ToDouble(data[3]);
            double amount = 0;
            string[] upbit_trade_chk = new string[7];
            string coin = data[1].Replace("KRW-", "").Replace("BTC-", "");
            double price = Convert.ToDouble(dataGridView1.Rows[0].Cells[8].Value);
            double hoga = UPBIT_HOGA_LIMIT(price);
            // UUID가 없는경우
            if ((data[11] == null) || (data[11] == ""))
            {
                price += hoga;
                amount = Math.Round((krw * (1 - UPBIT_KRW_FEE)) / price, 8);
                while ((amount * price * (1 - UPBIT_KRW_FEE)) > krw) amount -= 0.00000005;
                krw = amount * price * (1 - UPBIT_KRW_FEE);
                upbit_trade_chk = UPBIT_REQUEST_주문("KRW-BTC", "bid", amount.ToString(), price.ToString(), "limit");
                data[3] = krw.ToString();
                data[6] = krw.ToString();
                data[11] = upbit_trade_chk[0];
                LineGridData3(data, sel);
                DELAY(100);
            }
            // UUID가 있는경우
            else
            {
                double money = Convert.ToDouble(data[3]);
                double spen_money = Convert.ToDouble(data[6]);
                // 이윤확인
                data[8] = UPBIT_BENEFIT_CHK(money, spen_money, data[1], data[2], data[4], Convert.ToDouble(data[5]), BINANCE_ORDERBOOK_SINGLE("BTCUSDT"), BINANCE_ORDERBOOK_SINGLE(data[2]), reg_amount).ToString();

                // 이윤있음
                if (Convert.ToDouble(data[8]) > RATE_THREASHOLD)
                {
                    // upbit_trade_chk: [0]UUID, [1]개당가격, [2]상태, [3]마켓, [4]남은갯수, [5]지불된수수료, [6]체결갯수
                    upbit_trade_chk = UPBIT_REQUEST_주문확인(data[11]);
                    // 구매완료
                    if (upbit_trade_chk[2] == "done")
                    {
                        amount = Convert.ToDouble(data[5]) + Convert.ToDouble(upbit_trade_chk[6]);
                        spen_money = Convert.ToDouble(data[6]) - ((Convert.ToDouble(upbit_trade_chk[1]) * Convert.ToDouble(upbit_trade_chk[6])) + Convert.ToDouble(upbit_trade_chk[5]));
                        data[0] = "구매";
                        data[3] = (money - spen_money).ToString();
                        data[4] = coin;
                        data[5] = "0";
                        data[6] = amount.ToString();
                        data[7] = "BTC";
                        data[11] = "";
                        LineGridData3(data, sel);
                    }
                    // 구매중 & 호가가 범위밖일때
                    else if ((price > Convert.ToDouble(upbit_trade_chk[1])) || ((price + hoga) < Convert.ToDouble(upbit_trade_chk[1])))
                    {
                        upbit_trade_chk = UPBIT_REQUEST_취소(data[11]);
                        if (upbit_trade_chk[0] == "error") upbit_trade_chk = UPBIT_REQUEST_주문확인(data[11]);
                        amount = Convert.ToDouble(data[5]) + Convert.ToDouble(upbit_trade_chk[6]);
                        spen_money = Convert.ToDouble(data[6]) - ((Convert.ToDouble(upbit_trade_chk[1]) * Convert.ToDouble(upbit_trade_chk[6])) + Convert.ToDouble(upbit_trade_chk[5]));
                        if (spen_money > 10000) // 구매주문 : 재주문
                        {
                            data[5] = amount.ToString();
                            data[6] = spen_money.ToString();
                            price += hoga;
                            amount = Math.Round((spen_money * (1 - UPBIT_KRW_FEE)) / price, 8);
                            while ((amount * price * (1 - UPBIT_KRW_FEE)) > spen_money) amount -= 0.00000001;
                            upbit_trade_chk = UPBIT_REQUEST_주문("KRW-BTC", "bid", amount.ToString(), price.ToString(), "limit");
                            data[11] = upbit_trade_chk[0];
                            LineGridData3(data, sel);
                            DELAY(100);
                        }
                        else // 구매완료 : 10000원이하는 취소하고 넘어감
                        {
                            data[0] = "구매";
                            data[3] = (money - spen_money).ToString();
                            data[4] = coin;
                            data[5] = "0";
                            data[6] = amount.ToString();
                            data[7] = "BTC";
                            data[11] = "";
                            LineGridData3(data, sel);
                        }
                        DELAY(100);
                    }
                    else SetGridData3(data[9], sel, 9);
                    DELAY(100);
                }
                // 이윤없음
                else
                {
                    upbit_trade_chk = UPBIT_REQUEST_취소(data[11]);
                    if (upbit_trade_chk[0] == "error") upbit_trade_chk = UPBIT_REQUEST_주문확인(data[11]);
                    amount = Convert.ToDouble(data[5]) + Convert.ToDouble(upbit_trade_chk[6]);
                    spen_money = Convert.ToDouble(data[6]) - ((Convert.ToDouble(upbit_trade_chk[1]) * Convert.ToDouble(upbit_trade_chk[6])) + Convert.ToDouble(upbit_trade_chk[5]));
                    if ((money - spen_money) > 10000)
                    {
                        data[0] = "판매";
                        data[2] = "KRW-BTC";
                        data[4] = "BTC";
                        data[5] = amount.ToString();
                        data[6] = "0";
                        data[7] = "KRW";
                        data[11] = "";
                        LineGridData3(data, sel);
                    }
                    else
                    {
                        data[0] = "제거";
                        LineGridData3(data, sel);
                    }
                    DELAY(100);
                }
                DELAY(200);
            }
        }
        private void UPBIT_구매(int sel, string[] data, double reg_amount)
        {
            // data : [0]상태, [1]구매마켓, [2]판매마켓, [3]원금, [4]보유코인, [5]보유갯수, [6]소비갯수, [7]소비코인, [8]기대, [9]수익, [10]시간, [11]UUID(TXID)
            // upbit_trade_chk: [0]UUID, [1]개당가격, [2]상태, [3]마켓, [4]남은갯수, [5]지불된수수료, [6]체결갯수
            double price = 0;
            double amount = 0;
            double money = Convert.ToDouble(data[3]);
            double spen_money = Convert.ToDouble(data[6]);
            string[] upbit_trade_chk = new string[7];
            bool buy_market_krw = (data[1].Contains("KRW")) ? true : false;
            string coin = data[1].Replace("KRW-", "").Replace("BTC-", "");
            if (buy_market_krw) price = Convert.ToDouble(dataGridView1.Rows[GRID_ROW_INDEX(dataGridView1, data[1], 1)].Cells[8].Value);
            else price = Convert.ToDouble(dataGridView1.Rows[GRID_ROW_INDEX(dataGridView1, data[1], 2)].Cells[10].Value);
            double hoga = (buy_market_krw) ? UPBIT_HOGA_LIMIT(price) : 0.00000005;
            // 첫주문 UUID 없음
            if ((data[11] == null) || (data[11] == ""))
            {
                price += hoga;
                if (buy_market_krw)
                {
                    amount = Math.Round((spen_money * (1 - UPBIT_KRW_FEE)) / price, 8);
                    while ((amount * price * (1 - UPBIT_KRW_FEE)) > spen_money) amount -= 0.00000005;
                }
                else
                {
                    amount = Math.Round((spen_money * (1 - UPBIT_TRADE_FEE)) / price, 8);
                    while ((amount * price * (1 - UPBIT_TRADE_FEE)) > spen_money) amount -= 0.00000005;
                }
                upbit_trade_chk = UPBIT_REQUEST_주문(data[1], "bid", amount.ToString(), price.ToString(), "limit");
                data[11] = upbit_trade_chk[0];
                LineGridData3(data, sel);
                DELAY(100);
            }
            // UUID가 있는경우
            else
            {
                data[8] = UPBIT_BENEFIT_CHK(money, spen_money, data[1], data[2], data[4], Convert.ToDouble(data[5]), BINANCE_ORDERBOOK_SINGLE("BTCUSDT"), BINANCE_ORDERBOOK_SINGLE(data[2]), reg_amount).ToString();

                // 이윤있음
                if (Convert.ToDouble(data[8]) > RATE_THREASHOLD)
                {
                    upbit_trade_chk = UPBIT_REQUEST_주문확인(data[11]);
                    // 구매완료
                    if (upbit_trade_chk[1] == "done")
                    {
                        amount = Convert.ToDouble(data[5]) + Convert.ToDouble(upbit_trade_chk[6]);
                        spen_money = Convert.ToDouble(data[6]) - ((Convert.ToDouble(upbit_trade_chk[1]) * Convert.ToDouble(upbit_trade_chk[6])) + Convert.ToDouble(upbit_trade_chk[5]));
                        double spen_money_krw = (buy_market_krw) ? spen_money : spen_money * Convert.ToDouble(dataGridView1.Rows[0].Cells[8].Value);
                        data[0] = "전송";
                        data[3] = (money - spen_money_krw).ToString();
                        data[4] = coin;
                        data[5] = amount.ToString();
                        data[6] = "0";
                        data[7] = "";
                        data[11] = "";
                        LineGridData3(data, sel);
                    }
                    // 구매중 & 호가가 범위밖일때
                    else if ((price > Convert.ToDouble(upbit_trade_chk[1])) || ((price + hoga) < Convert.ToDouble(upbit_trade_chk[1])))
                    {
                        upbit_trade_chk = UPBIT_REQUEST_취소(data[11]);
                        if (upbit_trade_chk[0] == "error") upbit_trade_chk = UPBIT_REQUEST_주문확인(data[11]);
                        amount = Convert.ToDouble(data[5]) + Convert.ToDouble(upbit_trade_chk[6]);
                        spen_money = Convert.ToDouble(data[6]) - ((Convert.ToDouble(upbit_trade_chk[1]) * Convert.ToDouble(upbit_trade_chk[6])) + Convert.ToDouble(upbit_trade_chk[5]));
                        double spen_money_krw = (buy_market_krw) ? spen_money : spen_money * Convert.ToDouble(dataGridView1.Rows[0].Cells[8].Value);
                        if (spen_money_krw > 10000) // 구매주문 : 재주문
                        {
                            data[5] = amount.ToString();
                            data[6] = spen_money.ToString();
                            price += hoga;
                            if (buy_market_krw)
                            {
                                amount = Math.Round((spen_money * (1 - UPBIT_KRW_FEE)) / price, 8);
                                while ((amount * price * (1 - UPBIT_KRW_FEE)) > spen_money) amount -= 0.00000005;
                            }
                            else
                            {
                                amount = Math.Round((spen_money * (1 - UPBIT_TRADE_FEE)) / price, 8);
                                while ((amount * price * (1 - UPBIT_TRADE_FEE)) > spen_money) amount -= 0.00000005;
                            }
                            upbit_trade_chk = UPBIT_REQUEST_주문(data[1], "bid", amount.ToString(), price.ToString(), "limit");
                            data[11] = upbit_trade_chk[0];
                            LineGridData3(data, sel);
                            DELAY(100);
                        }
                        else // 구매완료 : 10000원이하는 취소하고 넘어감
                        {
                            data[0] = "전송";
                            data[3] = (money - spen_money_krw).ToString();
                            data[4] = coin;
                            data[5] = amount.ToString();
                            data[6] = "0";
                            data[7] = "";
                            data[11] = "";
                            LineGridData3(data, sel);
                        }
                        DELAY(100);
                    }
                    else SetGridData3(data[8], sel, 9);
                    DELAY(100);
                }
                // 이윤없음
                else
                {
                    upbit_trade_chk = UPBIT_REQUEST_취소(data[11]);
                    if (upbit_trade_chk[0] == "error") upbit_trade_chk = UPBIT_REQUEST_주문확인(data[11]);
                    amount = Convert.ToDouble(upbit_trade_chk[6]) + Convert.ToDouble(data[5]);
                    // 매수포기 : 제거
                    if (amount == 0) { data[0] = "제거"; LineGridData3(data, sel); }
                    // 매수포기 : 코인보유
                    else
                    {
                        spen_money = Convert.ToDouble(data[6]) - ((Convert.ToDouble(upbit_trade_chk[1]) * Convert.ToDouble(upbit_trade_chk[6])) + Convert.ToDouble(upbit_trade_chk[5]));
                        double spen_money_krw = (buy_market_krw) ? spen_money : spen_money * Convert.ToDouble(dataGridView1.Rows[0].Cells[8].Value);
                        data[0] = "보유";
                        data[1] = "";
                        data[2] = "";
                        data[3] = (money - spen_money_krw).ToString();
                        data[4] = coin;
                        data[5] = amount.ToString();
                        data[6] = "0";
                        data[7] = "";
                        data[11] = "";
                        LineGridData3(data, sel);
                    }
                    DELAY(100);
                }
                DELAY(200);
            }
        }
        private void UPBIT_전송(int sel, string[] data)
        {
            // upbit_trans_chk : [0]uuid, [1]코인, [2]txid, [3]상태, [4]생성시간, [5]종료시간, [6]출금갯수, [7]수수료
            string[] upbit_trans_chk = new string[8];
            if ((data[11] == null) || (data[11] == ""))
            {
                int index = GRID_ROW_INDEX(dataGridView9, data[4], 0);
                string[] fee = UPBIT_REQUEST_출금가능정보(data[4]);
                SetGridData9(fee[0], index, 1);
                SetGridData9(fee[1], index, 7);
                if ((fee[0] != "error") && (dataGridView9.Rows[index].Cells[2].Value.ToString() != "error"))
                {
                    double trans_amount = Convert.ToDouble(data[5]) - Convert.ToDouble(fee[0]);
                    double trans_buff = Math.Round(trans_amount, MIN_FLOAT(Convert.ToDouble(fee[1])));
                    trans_amount = (trans_amount > trans_buff) ? trans_buff : trans_buff - Convert.ToDouble(fee[1]);
                    string addr1 = dataGridView9.Rows[index].Cells[5].Value.ToString();
                    string addr2 = (dataGridView9.Rows[index].Cells[6].Value == null) ? null : dataGridView9.Rows[index].Cells[6].Value.ToString();
                    upbit_trans_chk = UPBIT_REQUEST_코인출금(data[4], trans_amount.ToString(), addr1, addr2);
                    if (upbit_trans_chk[0] != "error")
                    {
                        data[4] = upbit_trans_chk[1];
                        data[5] = upbit_trans_chk[6];
                        data[6] = "0";
                        data[10] = DateTime.Now.ToString();
                        data[11] = upbit_trans_chk[0]; // UUID
                        LineGridData3(data, sel);
                    }
                    DELAY(100);
                }
                else
                {
                    data[0] = "보유";
                    data[1] = "";
                    data[2] = "";
                    data[6] = "0";
                    data[7] = "";
                    data[11] = "";
                    LineGridData3(data, sel);
                }
                DELAY(100);
            }
            else
            {
                upbit_trans_chk = UPBIT_REQUEST_개별출금조회(data[11]);
                if (upbit_trans_chk[3] == "DONE")
                {
                    data[0] = "입금";
                    data[4] = upbit_trans_chk[1];
                    data[5] = upbit_trans_chk[6];
                    data[6] = "0";
                    data[11] = upbit_trans_chk[2]; // TXID
                    AddGridData4(data, 0);
                    data[0] = "제거";
                    LineGridData3(data, sel);
                }
                DELAY(100);
            }
        }
        private void UPBIT_입금(int sel, string[] data)
        {
            if ((data[11] == null) || (data[11] == ""))
            {
                data[0] = data[2].Contains("KRW") ? "판매" : "비투";
                data[7] = data[2].Contains("KRW") ? "KRW" : "BTC";
                LineGridData3(data, sel);
            }
            else
            {
                // upbit_trans_chk : [0]uuid, [1]코인, [2]txid, [3]상태, [4]생성시간, [5]종료시간, [6]입금갯수, [7]수수료
                string[] upbit_trans_chk = UPBIT_REQUEST_입금조회(data[4], data[11]);
                if ((upbit_trans_chk[2] == data[11]) && (upbit_trans_chk[3] == "ACCEPTED"))
                {
                    data[4] = upbit_trans_chk[1];
                    data[5] = upbit_trans_chk[6];
                    TimeSpan ts = DateTime.Now - Convert.ToDateTime(data[10]);
                    SetGridData9(ts.TotalSeconds.ToString(), GRID_ROW_INDEX(dataGridView9, data[4], 0), 9);
                    data[10] = "";
                    int index = GRID_ROW_INDEX(dataGridView9, data[4], 0);
                    double krwusdt = Convert.ToDouble(textBox32.Text);
                    string[] path = UPBIT_경로(data[4], Convert.ToDouble(data[5]));
                    double krw_money = Convert.ToDouble(path[0]);
                    double usdt_money = Convert.ToDouble(path[1]);
                    if ((krw_money > 50000) && (krw_money * 1.002 < usdt_money * krwusdt))
                    {
                        data[0] = "전송";
                        data[2] = path[3];
                        data[6] = "0";
                        data[7] = "";
                        data[11] = "";
                        LineGridData3(data, sel);
                    }
                    else if (Convert.ToDouble(data[5]) < Convert.ToDouble(dataGridView9.Rows[index].Cells[7].Value)) { data[0] = "제거"; LineGridData3(data, sel); }
                    else
                    {
                        data[0] = path[2].Contains("KRW") ? "판매" : "비투";
                        data[2] = path[2];
                        data[6] = "0";
                        data[7] = path[2].Contains("KRW") ? "KRW" : "BTC";
                        data[11] = "";
                        LineGridData3(data, sel);
                    }
                    DELAY(200);
                }
                DELAY(100);
            }
        }
        private void UPBIT_비투(int sel, string[] data)
        {
            double price = 0;
            double btc = 0;
            double amount = Convert.ToDouble(data[5]);
            string[] upbit_trade_chk = new string[7];
            int index = GRID_ROW_INDEX(dataGridView1, data[4], 0);
            price = Convert.ToDouble(dataGridView1.Rows[index].Cells[9].Value);
            double hoga = 0.00000005;
            // 첫주문 UUID 없음
            if ((data[11] == null) || (data[11] == ""))
            {
                price -= hoga;
                upbit_trade_chk = UPBIT_REQUEST_주문(data[2], "ask", amount.ToString(), price.ToString(), "limit");
                data[11] = upbit_trade_chk[0];
                LineGridData3(data, sel);
                DELAY(100);
            }
            // UUID 있음
            else
            {
                upbit_trade_chk = UPBIT_REQUEST_주문확인(data[11]);
                // 판매완료
                if (upbit_trade_chk[2] == "done")
                {
                    btc = Convert.ToDouble(data[6]) + ((Convert.ToDouble(upbit_trade_chk[6]) * Convert.ToDouble(upbit_trade_chk[1])) - Convert.ToDouble(upbit_trade_chk[5]));
                    data[0] = "판매";
                    data[2] = "KRW-BTC";
                    data[4] = "BTC";
                    data[5] = btc.ToString();
                    data[6] = "0";
                    data[7] = "KRW";
                    data[11] = "";
                    LineGridData3(data, sel);
                }
                // 판매중 & 호가가 범위밖일때
                else if ((price < Convert.ToDouble(upbit_trade_chk[1])) || ((price - hoga) > Convert.ToDouble(upbit_trade_chk[1])))
                {
                    // upbit_trade_chk: [0]UUID, [1]개당가격, [2]상태, [3]마켓, [4]남은갯수, [5]지불된수수료, [6]체결갯수
                    upbit_trade_chk = UPBIT_REQUEST_취소(data[11]);
                    if (upbit_trade_chk[0] == "error") upbit_trade_chk = UPBIT_REQUEST_주문확인(data[11]);
                    btc = Convert.ToDouble(data[6]) + ((Convert.ToDouble(upbit_trade_chk[6]) * Convert.ToDouble(upbit_trade_chk[1])) - Convert.ToDouble(upbit_trade_chk[5]));
                    amount = Convert.ToDouble(upbit_trade_chk[4]);
                    double spen_btc = amount * (price - hoga);
                    if (spen_btc > Convert.ToDouble(dataGridView6.Rows[GRID_ROW_INDEX(dataGridView6, data[2], 0)].Cells[1].Value)) // 판매주문 : 재주문
                    {
                        price -= hoga;
                        upbit_trade_chk = UPBIT_REQUEST_주문(data[2], "ask", amount.ToString(), price.ToString(), "limit");
                        data[5] = amount.ToString();
                        data[6] = btc.ToString();
                        data[11] = upbit_trade_chk[0];
                        LineGridData3(data, sel);
                        DELAY(100);
                    }
                    else // 판매완료 : 최소거래금액이하
                    {
                        data[0] = "판매";
                        data[2] = "KRW-BTC";
                        data[4] = "BTC";
                        data[5] = btc.ToString();
                        data[6] = "0";
                        data[7] = "KRW";
                        data[11] = "";
                        LineGridData3(data, sel);
                    }
                    DELAY(100);
                }
                DELAY(100);
            }
        }
        private void UPBIT_판매(int sel, string[] data)
        {
            double price = 0;
            double krw = 0;
            double amount = Convert.ToDouble(data[5]);
            string[] upbit_trade_chk = new string[7];
            int index = GRID_ROW_INDEX(dataGridView1, data[4], 0);
            price = Convert.ToDouble(dataGridView1.Rows[index].Cells[7].Value);
            double hoga = UPBIT_HOGA_LIMIT(price);
            // 첫주문 UUID 없음
            if ((data[11] == null) || (data[11] == ""))
            {
                price -= hoga;
                upbit_trade_chk = UPBIT_REQUEST_주문(data[2], "ask", amount.ToString(), price.ToString(), "limit");
                data[11] = upbit_trade_chk[0];
                LineGridData3(data, sel);
                DELAY(100);
            }
            // UUID 있음
            else
            {
                // upbit_trade_chk: [0]UUID, [1]개당가격, [2]상태, [3]마켓, [4]남은갯수, [5]지불된수수료, [6]체결갯수
                upbit_trade_chk = UPBIT_REQUEST_주문확인(data[11]);
                // 판매완료
                if (upbit_trade_chk[2] == "done")
                {
                    krw = Convert.ToDouble(data[6]) + ((Convert.ToDouble(upbit_trade_chk[6]) * Convert.ToDouble(upbit_trade_chk[1])) - Convert.ToDouble(upbit_trade_chk[5]));
                    data[0] = "종료";
                    data[4] = "KRW";
                    data[5] = krw.ToString();
                    data[6] = "0";
                    data[7] = "";
                    data[11] = "";
                    LineGridData3(data, sel);
                }
                // 판매중 & 호가가 범위밖일때
                else if ((price < Convert.ToDouble(upbit_trade_chk[1])) || ((price - hoga) > Convert.ToDouble(upbit_trade_chk[1])))
                {
                    // upbit_trade_chk: [0]UUID, [1]개당가격, [2]상태, [3]마켓, [4]남은갯수, [5]지불된수수료, [6]체결갯수
                    upbit_trade_chk = UPBIT_REQUEST_취소(data[11]);
                    if (upbit_trade_chk[0] == "error") upbit_trade_chk = UPBIT_REQUEST_주문확인(data[11]);
                    krw = Convert.ToDouble(data[6]) + ((Convert.ToDouble(upbit_trade_chk[6]) * Convert.ToDouble(upbit_trade_chk[1])) - Convert.ToDouble(upbit_trade_chk[5]));
                    amount = Convert.ToDouble(upbit_trade_chk[4]);
                    double spen_krw = amount * (price - hoga);
                    if (spen_krw > Convert.ToDouble(dataGridView6.Rows[GRID_ROW_INDEX(dataGridView6, data[2], 0)].Cells[1].Value)) // 판매주문 : 재주문
                    {
                        price -= hoga;
                        upbit_trade_chk = UPBIT_REQUEST_주문(data[2], "ask", amount.ToString(), price.ToString(), "limit");
                        data[5] = amount.ToString();
                        data[6] = krw.ToString();
                        data[11] = upbit_trade_chk[0];
                        LineGridData3(data, sel);
                        DELAY(100);
                    }
                    else // 판매완료 : 최소거래금액이하
                    {
                        data[0] = "종료";
                        data[4] = "KRW";
                        data[5] = krw.ToString();
                        data[6] = "0";
                        data[7] = "";
                        data[11] = "";
                        LineGridData3(data, sel);
                    }
                    DELAY(100);
                }
                DELAY(100);
            }
        }
        private void UPBIT_종료(int sel, string[] data)
        {
            string res = "";
            double money = 0;
            double krwusdt = Convert.ToDouble(textBox2.Text) / ((Convert.ToDouble(textBox5.Text) + Convert.ToDouble(textBox6.Text)) / 2);
            if (data[1].Contains("-")) money = Convert.ToDouble(data[3]);// UPBIT START
            else money = Convert.ToDouble(data[3]) * krwusdt; // BINANCE START
            double res_money = Convert.ToDouble(data[5]);
            double benefit = Math.Round((res_money - money) * 100 / money, 2);
            res = DateTime.Now.ToString() + "	" + benefit + "	" + data[1] + "	" + data[2] + "	" + data[3] + "	" + data[4] + "	" + data[5] + "	" + data[8];
            FILEWRITE(@"_data\_result.txt", res);
            SetText1(res + "\r\n");
            data[0] = "제거";
            LineGridData3(data, sel);
        }
        
        // THREAD for BINANCE
        private void BINANCE_REAL_TRADE()
        {
            while (SORT)
            {
                DateTime dt = DateTime.Now;

                if ((dataGridView4.RowCount == 0) && (BINANCE_BANK_COUNTER > 600)) { BINANCE_BANK_CHK(); BINANCE_BANK_COUNTER = 0; }
                else BINANCE_BANK_COUNTER++;
                BINANCE_BOU();                                  // 보유코인경로설정 : KRW or USDT
                BINANCE_TRADE_PROCESS();                        // 거래목록처리
                BINANCE_TRADE_REGISTER();                       // GRID2에서 새로운 거래등록

                MS_DELAY(1000, dt);
            }
        }
        private string[] BINANCE_경로(string coin, double amount)
        {
            int i = 0;
            double[] sell = new double[2];
            string[] res = new string[4];
            for (i = 0; i < dataGridView1.RowCount; i++)
            {
                if (dataGridView1.Rows[i].Cells[0].Value.ToString() == coin)
                {
                    // UPBIT
                    if ((dataGridView1.Rows[i].Cells[1].Value != null) && (dataGridView1.Rows[i].Cells[1].Value.ToString() != ""))
                    {
                        res[2] = dataGridView1.Rows[i].Cells[1].Value.ToString();
                        sell = UPBIT_SELL(amount, HOGA_NUM, res[2], i, 0);
                        if (sell[0] == 0) res[0] = sell[1].ToString();
                        else res[0] = "0";
                    }
                    else if ((dataGridView1.Rows[i].Cells[2].Value != null) && (dataGridView1.Rows[i].Cells[2].Value.ToString() != ""))
                    {
                        res[2] = dataGridView1.Rows[i].Cells[2].Value.ToString();
                        sell = UPBIT_SELL(amount, HOGA_NUM, res[2], i, 0);
                        if (sell[0] == 0) sell = UPBIT_SELL(sell[1], HOGA_NUM, "KRW-BTC", 0, 0);
                        if (sell[0] == 0) res[0] = sell[1].ToString();
                        if (sell[0] != 0) res[0] = "0";
                    }

                    // BINANCE
                    if ((dataGridView1.Rows[i].Cells[3].Value != null) && (dataGridView1.Rows[i].Cells[3].Value.ToString() != ""))
                    {
                        res[3] = dataGridView1.Rows[i].Cells[3].Value.ToString();
                        sell = BINANCE_SELL(BINANCE_ORDERBOOK_SINGLE(res[3]), amount, HOGA_NUM, 0);
                        if (sell[0] == 0) res[1] = sell[1].ToString();
                        else res[1] = "0";
                    }
                    else if ((dataGridView1.Rows[i].Cells[4].Value != null) && (dataGridView1.Rows[i].Cells[4].Value.ToString() != ""))
                    {
                        res[3] = dataGridView1.Rows[i].Cells[4].Value.ToString();
                        sell = BINANCE_SELL(BINANCE_ORDERBOOK_SINGLE(res[3]), amount, HOGA_NUM, 0);
                        if (sell[0] == 0) sell = BINANCE_SELL(BINANCE_ORDERBOOK_SINGLE("BTCUSDT"), sell[1], HOGA_NUM, 0);
                        if (sell[0] == 0) res[1] = sell[1].ToString();
                        if (sell[0] != 0) res[1] = "0";
                    }
                    break;
                }
            }
            return res;
        }
        private void BINANCE_BOU()
        {
            int i = 0;
            string coin = null;
            double amount = 0;
            double krwusdt = Convert.ToDouble(textBox32.Text);
            for (i = 0; i < dataGridView4.RowCount; i++)
            {
                if ((dataGridView4.Rows[i].Cells[0].Value != null) && (dataGridView4.Rows[i].Cells[0].Value.ToString() == "보유"))
                {
                    coin = dataGridView4.Rows[i].Cells[4].Value.ToString();
                    amount = Convert.ToDouble(dataGridView4.Rows[i].Cells[5].Value);

                    string[] path = BINANCE_경로(coin, amount);
                    double krw_money = Convert.ToDouble(path[0]);
                    double usdt_money = Convert.ToDouble(path[1]);
                    int index = GRID_ROW_INDEX(dataGridView9, coin, 0);
                    bool trans = (dataGridView9.Rows[index].Cells[1].Value.ToString() != "error") && (dataGridView9.Rows[index].Cells[2].Value.ToString() != "error");
                    if ((usdt_money > 50) && (usdt_money * 1.002 < krw_money / krwusdt) && trans)
                    {
                        string[] data = new string[12];
                        data[0] = "전송";
                        data[1] = path[3];
                        data[2] = path[2];
                        data[3] = usdt_money.ToString();
                        data[4] = coin;
                        data[5] = (amount - Convert.ToDouble(dataGridView9.Rows[index].Cells[2].Value)).ToString();
                        data[6] = "0";
                        data[7] = "";
                        data[11] = "";
                        LineGridData4(data, i);
                    }
                    else if (amount < Convert.ToDouble(dataGridView9.Rows[index].Cells[8].Value)) RemoveGridData4(i);
                    else
                    {
                        string[] data = new string[12];
                        data[0] = path[3].Contains("USDT") ? "판매" : "비투";
                        data[1] = path[3];
                        data[2] = path[3];
                        data[3] = usdt_money.ToString();
                        data[4] = coin;
                        data[5] = amount.ToString();
                        data[6] = "0";
                        data[7] = path[3].Contains("USDT") ? "USDT" : "BTC";
                        data[11] = "";
                        LineGridData4(data, i);
                    }
                    DELAY(200);
                }
            }
        }
        private void BINANCE_TRADE_PROCESS()
        {
            // data : [0]상태, [1]구매마켓, [2]판매마켓, [3]원금, [4]보유코인, [5]보유갯수, [6]소비갯수, [7]소비코인, [8]기대, [9]수익, [10]시간, [11]UUID(TXID)
            int i = 0;
            int j = 0;
            for (i = 0; i < dataGridView4.Rows.Count; i++)
            {
                string[] data = GRID_DATA(dataGridView4, i);
                string coin = (data[1].Contains("USDT")) ? data[1].Replace("USDT", "") : data[1].Replace("BTC", "");
                double reg_amount = 0;
                for (j = 0; j < dataGridView4.Rows.Count; j++) if (coin == dataGridView4.Rows[j].Cells[4].Value.ToString()) reg_amount += (i == j) ? 0 : Convert.ToDouble(dataGridView4.Rows[j].Cells[5].Value);
                switch (data[0])
                {
                    case "대기": BINANCE_대기(i, data, reg_amount); break;
                    case "비트": BINANCE_비트(i, data, reg_amount); break;
                    case "구매": BINANCE_구매(i, data, reg_amount); break;
                    case "전송": BINANCE_전송(i, data); break;
                    case "입금": BINANCE_입금(i, data); break;
                    case "비투": BINANCE_비투(i, data); break;
                    case "판매": BINANCE_판매(i, data); break;
                    case "종료": BINANCE_종료(i, data); break;
                }
            }
            for (i = 0; i < dataGridView4.Rows.Count; i++)
            {
                string[] data = GRID_DATA(dataGridView4, i);
                if (data[0] == "제거") RemoveGridData4(i);
                else 수익률(false, i, data);
            }
        }
        private void BINANCE_TRADE_REGISTER()
        {
            int i = 0;
            int j = 0;
            int run = 0;
            int count = 0;
            int index = 0;
            int binance_connect_count = 1;
            int[] best_index = new int[2];
            string[] order_set = new string[10];
            string[,,] max_set = new string[8, 4, SORT_NUM];
            double max = 0;
            double[,] hoga_set = new double[4, HOGA_NUM];
            double[,] binance_btc_hoga = BINANCE_ORDERBOOK_SINGLE("BTCUSDT");
            binance_connect_count++;
            for (i = 0; i < SORT_NUM; i++)
                if (Convert.ToDouble(textBox2.Text) < Convert.ToDouble(GRID5[0, i])) { count++; for (j = 0; j < 4; j++) max_set[5, j, i] = GRID5[j, i]; }
            string[,] res = new string[dataGridView8.ColumnCount, count];

            index = 5; max = RATE_THREASHOLD;
            for (i = 0; i < SORT_NUM; i++)
            {
                if ((max_set[index, 1, i] != null) && (max_set[index, 3, i] != null))
                {
                    bool chk = true;
                    for (j = 0; j < dataGridView4.Rows.Count; j++)
                        if (((dataGridView4.Rows[j].Cells[0].Value.ToString() == "대기") || (dataGridView4.Rows[j].Cells[0].Value.ToString() == "구매") || (dataGridView4.Rows[j].Cells[0].Value.ToString() == "비트")) && (dataGridView4.Rows[j].Cells[1].Value.ToString() == max_set[index, 1, i])) chk = false;
                    if (chk)
                    {
                        res[0, run] = max_set[index, 1, i]; res[dataGridView8.ColumnCount - 1, run] = max_set[index, 3, i];
                        double reg_amount = 0;
                        int max_set_index = Convert.ToInt32(max_set[index, 2, i]);
                        reg_amount += AMOUNT_CHK(dataGridView3, dataGridView1.Rows[max_set_index].Cells[0].Value.ToString());
                        reg_amount += AMOUNT_CHK(dataGridView4, dataGridView1.Rows[max_set_index].Cells[0].Value.ToString());
                        hoga_set = BINANCE_ORDERBOOK_SINGLE(max_set[index, 1, i]); binance_connect_count++;
                        for (j = 1; j < dataGridView8.ColumnCount - 1; j++)
                        {
                            double money = ((Convert.ToDouble(textBox5.Text) + Convert.ToDouble(textBox6.Text)) / 2) * j;
                            string base_coin = (max_set[index, 1, i].Contains("USDT")) ? "USDT" : "BTC";
                            res[j, run] = BINANCE_BENEFIT_CHK(money, money, max_set[index, 1, i], max_set[index, 3, i], base_coin, 0, binance_btc_hoga, hoga_set, reg_amount).ToString();
                            if (max < Convert.ToDouble(res[j, run])) { max = Convert.ToDouble(res[j, run]); best_index[0] = i; best_index[1] = j; }
                        }
                        run++;
                    }
                }
            }
            if ((SORT) && (max > RATE_THREASHOLD))
            {
                order_set[0] = "대기";
                order_set[1] = max_set[index, 1, best_index[0]];
                order_set[2] = max_set[index, 3, best_index[0]];
                order_set[3] = (((Convert.ToDouble(textBox5.Text) + Convert.ToDouble(textBox6.Text)) / 2) * best_index[1]).ToString();
                order_set[4] = "";
                order_set[5] = "0";
                order_set[6] = order_set[3];
                order_set[7] = "USDT";
                order_set[8] = max.ToString();
                order_set[9] = "0";
                AddGridData4(order_set, index);
            }

            if (run > 0) SetGridData8(res);
            DELAY(binance_connect_count * 100);
        }
        private void BINANCE_대기(int sel, string[] data, double reg_amount)
        {
            int i = 0;
            bool chk = false;
            double usdt = Convert.ToDouble(textBox10.Text.Replace(",", ""));
            for (i = 0; i < dataGridView4.RowCount; i++)
            {
                if (sel != i)
                {
                    if (data[1] == dataGridView4.Rows[i].Cells[1].Value.ToString()) chk = true;
                    if ((dataGridView4.Rows[i].Cells[7].Value != null) && (dataGridView4.Rows[i].Cells[7].Value.ToString() == "USDT")) usdt -= Convert.ToDouble(dataGridView4.Rows[i].Cells[6].Value); // 사용가능 USDT
                }
            }
            usdt = (Convert.ToDouble(data[6]) < usdt) ? Convert.ToDouble(data[6]) : usdt;
            string coin = (data[1].Contains("USDT")) ? data[1].Replace("USDT", "") : data[1].Replace("BTC", "");
            bool buy_market_usdt = (data[1].Contains("USDT")) ? true : false;
            int index = GRID_ROW_INDEX(dataGridView9, coin, 0);
            double trans_speed = Convert.ToDouble(dataGridView9.Rows[index].Cells[10].Value);
            double usdt_need = 0;
            if (trans_speed == 0) usdt_need = 100;
            else usdt_need = Convert.ToDouble(data[3]);
            bool trans = (dataGridView9.Rows[index].Cells[1].Value.ToString() != "error") && (dataGridView9.Rows[index].Cells[2].Value.ToString() != "error");
            if ((reg_amount != 0) && (trans_speed > 3600)) { data[0] = "제거"; LineGridData4(data, sel); } // 중복거래있고 전송시간 60분 이상일경우 포기
            else if ((trans_speed == 0) && chk) { data[0] = "제거"; LineGridData4(data, sel); } // 중복거래있고 전송시간 모를경우 포기
            else if (trans) // 거래가능
            {
                data[8] = BINANCE_BENEFIT_CHK(usdt, usdt, data[1], data[2], data[4], Convert.ToDouble(data[5]), BINANCE_ORDERBOOK_SINGLE("BTCUSDT"), BINANCE_ORDERBOOK_SINGLE(data[1]), reg_amount).ToString();
                if (Convert.ToDouble(data[8]) > RATE_THREASHOLD)
                {
                    data[0] = (buy_market_usdt) ? "구매" : "비트";
                    data[3] = usdt_need.ToString();
                    data[4] = (buy_market_usdt) ? coin : "BTC";
                    data[5] = "0";
                    data[6] = data[3];
                    data[7] = "USDT";
                    LineGridData4(data, sel);
                }
                else { data[0] = "제거"; LineGridData4(data, sel); }
                DELAY(200);
            }
            else { data[0] = "제거"; LineGridData4(data, sel); }
        }
        private void BINANCE_비트(int sel, string[] data, double reg_amount)
        {
            // data : [0]상태, [1]구매마켓, [2]판매마켓, [3]원금, [4]보유코인, [5]보유갯수, [6]소비갯수, [7]소비코인, [8]기대, [9]수익, [10]시간, [11]UUID(TXID)
            // [0]id, [1]symbol, [2]status, [3]side, [4]price, [5]o_quantity, [6]e_quantity, [7]timeinforce
            double amount = 0;
            string[] binance_trade_chk = new string[8];
            string coin = data[1].Replace("USDT", "");
            int index = GRID_ROW_INDEX(dataGridView7, "BTCUSDT", 0);
            double money = Convert.ToDouble(data[3]);
            double spen_money = Convert.ToDouble(data[6]);
            double price = Convert.ToDouble(dataGridView1.Rows[0].Cells[12].Value);
            double hoga = Convert.ToDouble(dataGridView7.Rows[index].Cells[2].Value);
            double min_amount = Convert.ToDouble(dataGridView7.Rows[index].Cells[4].Value);
            int min_amount_float = MIN_FLOAT(min_amount);
            // UUID가 없는경우
            if ((data[11] == null) || (data[11] == ""))
            {
                price += hoga;
                amount = Math.Round(spen_money / price, min_amount_float);
                while (amount * price > spen_money) amount -= min_amount;
                spen_money = amount * price;
                data[3] = spen_money.ToString();
                data[6] = spen_money.ToString();
                binance_trade_chk = BINANCE_REQUEST_주문("BTCUSDT", true, Convert.ToDecimal(amount), Convert.ToDecimal(price));
                data[11] = binance_trade_chk[0];
                LineGridData4(data, sel);
                DELAY(100);
            }
            // UUID가 있는경우
            else
            {
                // 이윤확인
                data[8] = BINANCE_BENEFIT_CHK(money, spen_money, data[1], data[2], data[4], Convert.ToDouble(data[5]), BINANCE_ORDERBOOK_SINGLE("BTCUSDT"), BINANCE_ORDERBOOK_SINGLE(data[1]), reg_amount).ToString();
                // 이윤있음
                if (Convert.ToDouble(data[8]) > RATE_THREASHOLD)
                {
                    binance_trade_chk = BINANCE_REQUEST_주문확인("BTCUSDT", Convert.ToInt64(data[11]));
                    // 구매완료
                    if (binance_trade_chk[2] == "Filled")
                    {
                        amount = Convert.ToDouble(data[5]) + (Convert.ToDouble(binance_trade_chk[6]) * (1 - BINANCE_TRADE_FEE));
                        spen_money -= Convert.ToDouble(binance_trade_chk[4]) * Convert.ToDouble(binance_trade_chk[6]);
                        data[0] = "구매";
                        data[3] = (money - spen_money).ToString();
                        data[4] = coin;
                        data[5] = "0";
                        data[6] = amount.ToString();
                        data[7] = "BTC";
                        data[11] = "";
                        LineGridData4(data, sel);
                    }
                    // 구매중 & 호가가 범위밖일때
                    else if ((price > Convert.ToDouble(binance_trade_chk[4])) || ((price + hoga) < Convert.ToDouble(binance_trade_chk[4])))
                    {
                        binance_trade_chk = BINANCE_REQUEST_취소("BTCUSDT", Convert.ToInt64(data[11]));
                        if (binance_trade_chk[0] == "error") binance_trade_chk = BINANCE_REQUEST_주문확인("BTCUSDT", Convert.ToInt64(data[11]));
                        amount = Convert.ToDouble(data[5]) + (Convert.ToDouble(binance_trade_chk[6]) * (1 - BINANCE_TRADE_FEE));
                        spen_money -= Convert.ToDouble(binance_trade_chk[4]) * Convert.ToDouble(binance_trade_chk[6]);
                        if (spen_money > 10) // 구매주문 : 재주문
                        {
                            data[5] = amount.ToString();
                            data[6] = spen_money.ToString();
                            price += hoga;
                            amount = Math.Round(spen_money / price, min_amount_float);
                            while (amount * price > spen_money) amount -= min_amount;
                            binance_trade_chk = BINANCE_REQUEST_주문("BTCUSDT", true, Convert.ToDecimal(amount), Convert.ToDecimal(price));
                            data[11] = binance_trade_chk[0];
                            LineGridData4(data, sel);
                            DELAY(100);
                        }
                        else // 구매완료 : 10불 이하는 취소하고 넘어감
                        {
                            data[0] = "구매";
                            data[3] = (money - spen_money).ToString();
                            data[4] = coin;
                            data[5] = "0";
                            data[6] = amount.ToString();
                            data[7] = "BTC";
                            data[11] = "";
                            LineGridData4(data, sel);
                        }
                        DELAY(100);
                    }
                    else SetGridData4(data[9], sel, 9);
                    DELAY(100);
                }
                // 이윤없음
                else
                {
                    binance_trade_chk = BINANCE_REQUEST_취소("BTCUSDT", Convert.ToInt64(data[11]));
                    if (binance_trade_chk[0] == "error") binance_trade_chk = BINANCE_REQUEST_주문확인("BTCUSDT", Convert.ToInt64(data[11]));
                    amount = Convert.ToDouble(data[5]) + (Convert.ToDouble(binance_trade_chk[6]) * (1 - BINANCE_TRADE_FEE));
                    spen_money -= Convert.ToDouble(binance_trade_chk[4]) * Convert.ToDouble(binance_trade_chk[6]);
                    if ((money - spen_money) > 10)
                    {
                        data[0] = "판매";
                        data[2] = "BTCUSDT";
                        data[4] = "BTC";
                        data[5] = amount.ToString();
                        data[6] = "0";
                        data[7] = "USDT";
                        data[11] = "";
                        LineGridData4(data, sel);
                    }
                    else
                    {
                        data[0] = "제거";
                        LineGridData4(data, sel);
                    }
                    DELAY(100);
                }
                DELAY(200);
            }
        }
        private void BINANCE_구매(int sel, string[] data, double reg_amount)
        {
            // data : [0]상태, [1]구매마켓, [2]판매마켓, [3]원금, [4]보유코인, [5]보유갯수, [6]소비갯수, [7]소비코인, [8]기대, [9]수익, [10]시간, [11]UUID(TXID)
            // [0]id, [1]symbol, [2]status, [3]side, [4]price, [5]o_quantity, [6]e_quantity, [7]timeinforce
            double price = 0;
            double amount = 0;
            double spen_money_usdt = 0;
            string[] binance_trade_chk = new string[7];
            double money = Convert.ToDouble(data[3]);
            double spen_money = Convert.ToDouble(data[6]);
            bool buy_market_usdt = (data[1].Contains("USDT")) ? true : false;
            string coin = (data[1].Contains("USDT")) ? data[1].Replace("USDT", "") : data[1].Replace("BTC", "");
            if (buy_market_usdt) price = Convert.ToDouble(dataGridView1.Rows[GRID1_INDEX(data[1], 3)].Cells[12].Value);
            else price = Convert.ToDouble(dataGridView1.Rows[GRID1_INDEX(data[1], 4)].Cells[14].Value);
            int index = GRID_ROW_INDEX(dataGridView7, data[1], 0);
            double hoga = Convert.ToDouble(dataGridView7.Rows[index].Cells[2].Value);
            double min_amount = Convert.ToDouble(dataGridView7.Rows[index].Cells[4].Value);
            int min_amount_float = MIN_FLOAT(min_amount);
            // 첫주문 UUID 없음
            if ((data[11] == null) || (data[11] == ""))
            {
                price += hoga;
                amount = Math.Round(spen_money / price, min_amount_float);
                while (amount * price > spen_money) amount -= min_amount;
                binance_trade_chk = BINANCE_REQUEST_주문(data[1], true, Convert.ToDecimal(amount), Convert.ToDecimal(price));
                data[11] = binance_trade_chk[0];
                LineGridData4(data, sel);
                DELAY(100);
            }
            // UUID가 있는경우
            else
            {
                data[8] = BINANCE_BENEFIT_CHK(money, spen_money, data[1], data[2], data[4], Convert.ToDouble(data[5]), BINANCE_ORDERBOOK_SINGLE("BTCUSDT"), BINANCE_ORDERBOOK_SINGLE(data[1]), reg_amount).ToString();

                // 이윤있음
                if (Convert.ToDouble(data[8]) > RATE_THREASHOLD)
                {
                    binance_trade_chk = BINANCE_REQUEST_주문확인(data[1], Convert.ToInt64(data[11]));
                    // 구매완료
                    if (binance_trade_chk[2] == "Filled")
                    {
                        amount = Convert.ToDouble(data[5]) + (Convert.ToDouble(binance_trade_chk[6]) * (1 - BINANCE_TRADE_FEE));
                        spen_money -= Convert.ToDouble(binance_trade_chk[4]) * Convert.ToDouble(binance_trade_chk[6]);
                        spen_money_usdt = (buy_market_usdt) ? spen_money : spen_money * Convert.ToDouble(dataGridView1.Rows[0].Cells[12].Value);
                        data[0] = "전송";
                        data[3] = (money - spen_money_usdt).ToString();
                        data[4] = coin;
                        data[5] = amount.ToString();
                        data[6] = "0";
                        data[7] = "";
                        data[11] = "";
                        LineGridData4(data, sel);
                    }
                    // 구매중 & 호가가 범위밖일때
                    else if ((price > Convert.ToDouble(binance_trade_chk[4])) || ((price + hoga) < Convert.ToDouble(binance_trade_chk[4])))
                    {
                        binance_trade_chk = BINANCE_REQUEST_취소(data[1], Convert.ToInt64(data[11]));
                        if (binance_trade_chk[0] == "error") binance_trade_chk = BINANCE_REQUEST_주문확인(data[1], Convert.ToInt64(data[11]));
                        amount = Convert.ToDouble(data[5]) + (Convert.ToDouble(binance_trade_chk[6]) * (1 - BINANCE_TRADE_FEE));
                        spen_money -= Convert.ToDouble(binance_trade_chk[4]) * Convert.ToDouble(binance_trade_chk[6]);
                        spen_money_usdt = (buy_market_usdt) ? spen_money : spen_money * Convert.ToDouble(dataGridView1.Rows[0].Cells[12].Value);
                        if (spen_money_usdt > 10) // 구매주문 : 재주문
                        {
                            data[5] = amount.ToString();
                            data[6] = spen_money.ToString();
                            price += hoga;
                            amount = Math.Round(spen_money / price, min_amount_float);
                            while (amount * price > spen_money) amount -= min_amount;
                            binance_trade_chk = BINANCE_REQUEST_주문(data[1], true, Convert.ToDecimal(amount), Convert.ToDecimal(price));
                            data[11] = binance_trade_chk[0];
                            LineGridData4(data, sel);
                            DELAY(100);
                        }
                        else // 구매완료 : 10000원이하는 취소하고 넘어감
                        {
                            data[0] = "전송";
                            data[3] = (money - spen_money_usdt).ToString();
                            data[4] = coin;
                            data[5] = amount.ToString();
                            data[6] = "0";
                            data[7] = "";
                            data[11] = "";
                            LineGridData4(data, sel);
                        }
                        DELAY(100);
                    }
                    else SetGridData4(data[8], sel, 9);
                    DELAY(100);
                }
                // 이윤없음
                else
                {
                    binance_trade_chk = BINANCE_REQUEST_취소(data[1], Convert.ToInt64(data[11]));
                    if (binance_trade_chk[0] == "error") binance_trade_chk = BINANCE_REQUEST_주문확인(data[1], Convert.ToInt64(data[11]));
                    binance_trade_chk[6] = ((Convert.ToDouble(binance_trade_chk[6]) * (1 - BINANCE_TRADE_FEE)) + Convert.ToDouble(data[5])).ToString();
                    // 매수포기 : 제거
                    if (Convert.ToDouble(binance_trade_chk[6]) == 0) { data[0] = "제거"; LineGridData4(data, sel); }
                    // 매수포기 : 코인보유
                    else
                    {
                        spen_money -= (Convert.ToDouble(binance_trade_chk[4]) * Convert.ToDouble(binance_trade_chk[6])) * (1 + BINANCE_TRADE_FEE);
                        spen_money_usdt = (buy_market_usdt) ? spen_money : spen_money * Convert.ToDouble(dataGridView1.Rows[0].Cells[12].Value);
                        data[0] = "보유";
                        data[1] = "";
                        data[2] = "";
                        data[3] = (money - spen_money_usdt).ToString();
                        data[4] = coin;
                        data[5] = binance_trade_chk[6];
                        data[6] = "0";
                        data[7] = "";
                        data[11] = "";
                        LineGridData4(data, sel);
                    }
                    DELAY(100);
                }
                DELAY(200);
            }
        }
        private void BINANCE_전송(int sel, string[] data)
        {
            // [0]id, [1]status, [2]transactionid, [3]asset, [4]address, [5]amount, [6]applytime
            // status : [0]email sent, [1]cancelled, [2]awaiting approval, [3]rejected, [4]processing, [5]failure, [6]completed
            string[] binance_trans_chk = new string[7];
            if ((data[11] == null) || (data[11] == ""))
            {
                int index = GRID_ROW_INDEX(dataGridView9, data[4], 0);
                double buff = Convert.ToDouble(data[5]) - Convert.ToDouble(dataGridView9.Rows[index].Cells[2].Value);
                double trans_min = Convert.ToDouble(dataGridView9.Rows[index].Cells[2].Value);
                double trans_amount = Math.Round(buff, MIN_FLOAT(trans_min));
                while (trans_amount > buff) trans_amount -= trans_min;
                string addr1 = dataGridView9.Rows[index].Cells[3].Value.ToString();
                string addr2 = (dataGridView9.Rows[index].Cells[4].Value == null) ? null : dataGridView9.Rows[index].Cells[4].Value.ToString();
                binance_trans_chk = BINANCE_REQUEST_코인출금(data[4], Convert.ToDecimal(trans_amount), addr1, addr2);
                if (binance_trans_chk[0] != "true")
                {
                    data[5] = trans_amount.ToString();
                    data[6] = "0";
                    data[10] = DateTime.Now.ToString();
                    data[11] = binance_trans_chk[1]; // ID
                    LineGridData4(data, sel);
                }
                DELAY(100);
            }
            else
            {
                binance_trans_chk = BINANCE_REQUEST_출금조회(data[11]);
                if (binance_trans_chk[1] == "Completed")
                {
                    data[0] = "입금";
                    data[4] = binance_trans_chk[3];
                    data[5] = binance_trans_chk[5];
                    data[6] = "0";
                    data[11] = binance_trans_chk[2]; // TXID
                    AddGridData3(data, 0);
                    data[0] = "제거";
                    LineGridData4(data, sel);
                }
                DELAY(100);
            }
        }
        private void BINANCE_입금(int sel, string[] data)
        {
            if ((data[11] == null) || (data[11] == ""))
            {
                data[0] = data[2].Contains("USDT") ? "판매" : "비투";
                data[7] = data[2].Contains("USDT") ? "USDT" : "BTC";
                LineGridData3(data, sel);
            }
            else
            {
                // [0]status, [1]asset, [2]txid, [3]amount, [4]address, [5]inserttime
                string[] binance_trans_chk = BINANCE_REQUEST_입금조회(data[4], data[11]);
                if (binance_trans_chk[0] == "Success")
                {
                    data[4] = binance_trans_chk[1];
                    data[5] = binance_trans_chk[3];

                    TimeSpan ts = DateTime.Now - Convert.ToDateTime(data[10]);
                    SetGridData9(ts.TotalSeconds.ToString(), GRID_ROW_INDEX(dataGridView9, data[4], 0), 10);
                    data[10] = "";
                    int index = GRID_ROW_INDEX(dataGridView9, data[4], 0);
                    double krwusdt = Convert.ToDouble(textBox2.Text) / ((Convert.ToDouble(textBox5.Text) + Convert.ToDouble(textBox6.Text)) / 2);
                    string[] path = BINANCE_경로(data[4], Convert.ToDouble(data[5]));
                    double krw_money = Convert.ToDouble(path[0]);
                    double usdt_money = Convert.ToDouble(path[1]);
                    if ((usdt_money > 50) && (usdt_money * 1.002 < krw_money / krwusdt))
                    {
                        data[0] = "전송";
                        data[2] = path[2];
                        data[6] = "0";
                        data[7] = "";
                        data[11] = "";
                        LineGridData4(data, sel);
                    }
                    else if (Convert.ToDouble(data[5]) < Convert.ToDouble(dataGridView9.Rows[index].Cells[8].Value)) { data[0] = "제거"; LineGridData4(data, sel); }
                    else
                    {
                        data[0] = path[3].Contains("USDT") ? "판매" : "비투";
                        data[2] = path[3];
                        data[6] = "0";
                        data[7] = path[3].Contains("USDT") ? "USDT" : "BTC";
                        data[11] = "";
                        LineGridData4(data, sel);
                    }
                    DELAY(200);
                }
                DELAY(100);
            }
        }
        private void BINANCE_비투(int sel, string[] data)
        {
            double price = 0;
            double btc = 0;
            double buff = 0;
            double amount = Convert.ToDouble(data[5]);
            string[] binance_trade_chk = new string[8];
            int index = GRID_ROW_INDEX(dataGridView1, data[4], 0);
            int index2 = GRID_ROW_INDEX(dataGridView7, data[2], 0);
            price = Convert.ToDouble(dataGridView1.Rows[index].Cells[13].Value);
            double hoga = Convert.ToDouble(dataGridView7.Rows[index2].Cells[2].Value);
            double hoga_amount = Convert.ToDouble(dataGridView7.Rows[index2].Cells[4].Value);
            int min_amount_float = MIN_FLOAT(hoga_amount);
            // 첫주문 UUID 없음
            if ((data[11] == null) || (data[11] == ""))
            {
                price -= hoga;
                buff = Math.Round(amount, min_amount_float);
                while (buff > amount) buff -= hoga_amount;
                amount = buff;
                if (amount > Convert.ToDouble(dataGridView7.Rows[index2].Cells[3].Value)) // 판매주문
                {
                    binance_trade_chk = BINANCE_REQUEST_주문(data[2], false, Convert.ToDecimal(amount), Convert.ToDecimal(price));
                    if (binance_trade_chk[0].Contains("error")) { data[0] = "제거"; LineGridData4(data, sel); }
                    else { data[11] = binance_trade_chk[0]; LineGridData4(data, sel); }
                    DELAY(100);
                }
                else // 최소거래금액이하
                {
                    data[0] = "제거";
                    LineGridData4(data, sel);
                }
                DELAY(100);
            }
            // UUID 있음
            else
            {
                binance_trade_chk = BINANCE_REQUEST_주문확인(data[2], Convert.ToInt64(data[11]));
                // 판매완료
                if (binance_trade_chk[2] == "Filled")
                {
                    btc = Convert.ToDouble(data[6]) + ((Convert.ToDouble(binance_trade_chk[6]) * Convert.ToDouble(binance_trade_chk[4])) * (1 - BINANCE_TRADE_FEE));
                    data[0] = "판매";
                    data[2] = "BTCUSDT";
                    data[4] = "BTC";
                    data[5] = btc.ToString();
                    data[6] = "0";
                    data[7] = "USDT";
                    data[11] = "";
                    LineGridData4(data, sel);
                }
                // [0]id, [1]symbol, [2]status, [3]side, [4]price, [5]o_quantity, [6]e_quantity, [7]timeinforce
                // 판매중 & 호가가 범위밖일때
                else if ((price < Convert.ToDouble(binance_trade_chk[4])) || ((price - hoga) > Convert.ToDouble(binance_trade_chk[4])))
                {
                    binance_trade_chk = BINANCE_REQUEST_취소(data[2], Convert.ToInt64(data[11]));
                    if (binance_trade_chk[0] == "error") binance_trade_chk = BINANCE_REQUEST_주문확인(data[2], Convert.ToInt64(data[11]));
                    btc = Convert.ToDouble(data[6]) + ((Convert.ToDouble(binance_trade_chk[6]) * Convert.ToDouble(binance_trade_chk[4])) * (1 - BINANCE_TRADE_FEE));
                    amount = Convert.ToDouble(binance_trade_chk[5]) - Convert.ToDouble(binance_trade_chk[6]);
                    price -= hoga;
                    buff = Math.Round(amount, min_amount_float);
                    amount = (buff > amount) ? buff - hoga_amount : buff;
                    if (amount > Convert.ToDouble(dataGridView7.Rows[index2].Cells[3].Value)) // 판매주문 : 재주문
                    {
                        binance_trade_chk = BINANCE_REQUEST_주문(data[2], false, Convert.ToDecimal(amount), Convert.ToDecimal(price));
                        if (binance_trade_chk[0].Contains("error"))
                        {
                            data[0] = "판매";
                            data[2] = "BTCUSDT";
                            data[4] = "BTC";
                            data[5] = btc.ToString();
                            data[6] = "0";
                            data[7] = "USDT";
                            data[11] = "";
                            LineGridData4(data, sel);
                        }
                        else
                        {
                            data[5] = amount.ToString();
                            data[6] = btc.ToString();
                            data[11] = binance_trade_chk[0];
                            LineGridData4(data, sel);
                        }
                        DELAY(100);
                    }
                    else // 판매완료 : 최소거래금액이하
                    {
                        data[0] = "판매";
                        data[2] = "BTCUSDT";
                        data[4] = "BTC";
                        data[5] = btc.ToString();
                        data[6] = "0";
                        data[7] = "USDT";
                        data[11] = "";
                        LineGridData4(data, sel);
                    }
                    DELAY(100);
                }
                DELAY(100);
            }
        }
        private void BINANCE_판매(int sel, string[] data)
        {
            double price = 0;
            double usdt = 0;
            double buff = 0;
            double amount = Convert.ToDouble(data[5]);
            string[] binance_trade_chk = new string[8];
            int index = GRID_ROW_INDEX(dataGridView1, data[4], 0);
            int index2 = GRID_ROW_INDEX(dataGridView7, data[2], 0);
            price = Convert.ToDouble(dataGridView1.Rows[index].Cells[11].Value);
            double hoga = Convert.ToDouble(dataGridView7.Rows[index2].Cells[2].Value);
            double hoga_amount = Convert.ToDouble(dataGridView7.Rows[index2].Cells[4].Value);
            int min_amount_float = MIN_FLOAT(hoga_amount);
            // 첫주문 UUID 없음
            if ((data[11] == null) || (data[11] == ""))
            {
                price -= hoga;
                buff = Math.Round(amount, min_amount_float);
                amount = (buff > amount) ? buff - hoga_amount : buff;
                if (amount > Convert.ToDouble(dataGridView7.Rows[index2].Cells[3].Value)) // 판매주문
                {
                    binance_trade_chk = BINANCE_REQUEST_주문(data[2], false, Convert.ToDecimal(amount), Convert.ToDecimal(price));
                    if (binance_trade_chk[0].Contains("error")) { data[0] = "제거"; LineGridData4(data, sel); }
                    else { data[11] = binance_trade_chk[0]; LineGridData4(data, sel); }
                    DELAY(100);
                }
                else // 판매완료 : 최소거래금액이하
                {
                    data[0] = "종료";
                    data[4] = "USDT";
                    data[5] = usdt.ToString();
                    data[6] = "0";
                    data[7] = "";
                    data[11] = "";
                    LineGridData4(data, sel);
                }
                DELAY(100);
            }
            // UUID 있음
            else
            {
                binance_trade_chk = BINANCE_REQUEST_주문확인(data[2], Convert.ToInt64(data[11]));
                // 판매완료
                if (binance_trade_chk[2] == "Filled")
                {
                    usdt = Convert.ToDouble(data[6]) + ((Convert.ToDouble(binance_trade_chk[6]) * Convert.ToDouble(binance_trade_chk[4])) * (1 - BINANCE_TRADE_FEE));
                    data[0] = "종료";
                    data[4] = "USDT";
                    data[5] = usdt.ToString();
                    data[6] = "0";
                    data[7] = "";
                    data[11] = "";
                    LineGridData4(data, sel);
                }
                // 판매중 & 호가가 범위밖일때
                else if ((price < Convert.ToDouble(binance_trade_chk[4])) || ((price - hoga) > Convert.ToDouble(binance_trade_chk[4])))
                {
                    // [0]id, [1]symbol, [2]status, [3]side, [4]price, [5]o_quantity, [6]e_quantity, [7]timeinforce
                    binance_trade_chk = BINANCE_REQUEST_취소(data[2], Convert.ToInt64(data[11]));
                    if (binance_trade_chk[0] == "error") binance_trade_chk = BINANCE_REQUEST_주문확인(data[2], Convert.ToInt64(data[11]));
                    usdt = Convert.ToDouble(data[6]) + ((Convert.ToDouble(binance_trade_chk[6]) * Convert.ToDouble(binance_trade_chk[4])) * (1 - BINANCE_TRADE_FEE));
                    amount = Convert.ToDouble(binance_trade_chk[5]) - Convert.ToDouble(binance_trade_chk[6]);
                    price -= hoga;
                    buff = Math.Round(amount, min_amount_float);
                    amount = (buff > amount) ? buff - hoga_amount : buff;
                    if (amount > Convert.ToDouble(dataGridView7.Rows[index2].Cells[3].Value)) // 판매주문 : 재주문
                    {
                        binance_trade_chk = BINANCE_REQUEST_주문(data[2], false, Convert.ToDecimal(amount), Convert.ToDecimal(price));
                        if (binance_trade_chk[0].Contains("error"))
                        {
                            data[0] = "종료";
                            data[4] = "USDT";
                            data[5] = usdt.ToString();
                            data[6] = "0";
                            data[7] = "";
                            data[11] = "";
                            LineGridData4(data, sel);
                        }
                        else
                        {
                            data[5] = amount.ToString();
                            data[6] = usdt.ToString();
                            data[11] = binance_trade_chk[0];
                            LineGridData4(data, sel);
                        }
                        DELAY(100);
                    }
                    else // 판매완료 : 최소거래금액이하
                    {
                        data[0] = "종료";
                        data[4] = "USDT";
                        data[5] = usdt.ToString();
                        data[6] = "0";
                        data[7] = "";
                        data[11] = "";
                        LineGridData4(data, sel);
                    }
                    DELAY(100);
                }
                DELAY(100);
            }
        }
        private void BINANCE_종료(int sel, string[] data)
        {
            string res = "";
            double money = 0;
            double krwusdt = Convert.ToDouble(textBox2.Text) / ((Convert.ToDouble(textBox5.Text) + Convert.ToDouble(textBox6.Text)) / 2);
            if (data[1].Contains("-")) money = Convert.ToDouble(data[3]) / krwusdt;// UPBIT START
            else money = Convert.ToDouble(data[3]); // BINANCE START
            double res_money = Convert.ToDouble(data[5]);
            double benefit = Math.Round((res_money - money) * 100 / money, 2);
            res = DateTime.Now.ToString() + "	" + benefit + "	" + data[1] + "	" + data[2] + "	" + data[3] + "	" + data[4] + "	" + data[5] + "	" + data[8];
            FILEWRITE(@"_data\_result.txt", res);
            SetText1(res + "\r\n");
            data[0] = "제거";
            LineGridData4(data, sel);
        }
        
        

        // FUNCTION
        private static DateTime DELAY(int MS)
        {
            DateTime ThisMoment = DateTime.Now;
            TimeSpan duration = new TimeSpan(0, 0, 0, 0, MS);
            DateTime AfterWards = ThisMoment.Add(duration);
            while (AfterWards >= ThisMoment)
            {
                Application.DoEvents();
                ThisMoment = DateTime.Now;
            }
            return DateTime.Now;
        }
        private string TEXT_CUT(string html, string txt)
        {
            try { return html.Substring(html.IndexOf(txt) + txt.Length, html.Length - (html.IndexOf(txt) + txt.Length)); }
            catch { return "ERROR"; }
        }
        private string MONEY_POINT(string money)
        {
            try
            {
                if (money == "NaN") return "0";
                else
                {
                    if (money.Contains(","))
                    {
                        money = money.Replace(",", "");
                        return money;
                    }
                    else
                    {
                        string sub = "";
                        if (money.Contains("."))
                        {
                            sub = money.Substring(money.IndexOf(".") + 1, money.Length - (money.IndexOf(".") + 1));
                            money = money.Substring(0, money.IndexOf("."));
                        }
                        bool plus = true;
                        if (Convert.ToInt32(money) < 0)
                        {
                            plus = false;
                            money = money.Replace("-", "");
                        }
                        for (int i = 3; i < money.Length; i += 3)
                        {
                            if (money.Length > i)
                            {
                                money = money.Substring(0, money.Length - i) + "," + money.Substring(money.Length - i, i);
                                i++;
                            }
                        }
                        if (sub != "") money += "." + sub;
                        return (plus) ? money : "-" + money;
                    }
                }
            }
            catch
            {
                return "0";
            }
        }
        private void MS_DELAY(int ms, DateTime dt)
        {
            int mil = Convert.ToInt32(ms - (DateTime.Now - dt).TotalMilliseconds);
            if (mil > 0) DELAY(mil);
        }
        private void FILEWRITE(string filename, string str)
        {
            FileStream fs = new FileStream(filename, FileMode.Append, FileAccess.Write);
            //FileMode중 append는 이어쓰기. 파일이 없으면 만든다.
            StreamWriter sw = new StreamWriter(fs, Encoding.Default);
            sw.WriteLine(str);
            sw.Flush();
            sw.Close();
            fs.Close();
        }
        private string[] FILEREAD(string filename)
        {
            int count = 0;
            string[] line = new string[1000];
            StreamReader sr = new StreamReader(filename, Encoding.Default);
            while ((line[count] = sr.ReadLine()) != null) count++;
            sr.Close();
            string[] res = new string[count];
            for (int i = 0; i < count; i++) res[i] = line[i];
            return res;
        }
        private void CHROMEOPEN(int posx, int posy, int sizex, int sizey)
        {
            ChromeDriverService service = ChromeDriverService.CreateDefaultService();
            ChromeOptions options = new ChromeOptions();
            service.HideCommandPromptWindow = true;
            service.SuppressInitialDiagnosticInformation = true;
            options.LeaveBrowserRunning = false;
            options.AddArgument("--disable-extensions");
            options.AddArgument("--window-size=" + sizex + "," + sizey + "");
            options.AddArgument("--window-position=" + posx + "," + posy + "");

            DRIVER = new ChromeDriver(service, options);
            try { DRIVER.SwitchTo().Window(DRIVER.WindowHandles[1]); }
            catch { }
        }
        private string BINANCE_CONVERT(string txt)
        {
            if (txt == "BCHABC") txt = "BCH";
            else if (txt == "BCHSV") txt = "BSV";
            else if (txt == "BCH") txt = "BCHABC";
            else if (txt == "BSV") txt = "BCHSV";
            return txt;
        }
        private string[,] UPBIT_FEE_CHK(int num)
        {
            int i = 0;
            int j = 0;
            int count = 0;
            int fee_count = 0;
            string[] upbit_withdraw = new string[num];
            string[] upbit_fee = new string[num];
            DRIVER.Navigate().GoToUrl("https://www.upbit.com/service_center/guide");
            while (DRIVER.FindElements(By.TagName("div")).Count < 14) DELAY(1000); // 페이지 뜰때까지 기다림
            foreach (var elem in DRIVER.FindElements(By.TagName("li")))
            {
                if (elem.Text == "입출금 이용 안내") { elem.Click(); break; }
            }
            DELAY(100);

            IList<IWebElement> elems = DRIVER.FindElements(By.ClassName("tableB"));
            for (i = 0; i < elems.Count; i++)
            {
                if (elems[i].Text.Contains("출금수수료"))
                {
                    IList<IWebElement> ths = elems[i].FindElement(By.TagName("thead")).FindElement(By.TagName("tr")).FindElements(By.TagName("th"));
                    for (j = 0; j < ths.Count; j++) if (ths[j].Text != "구분") upbit_withdraw[count++] = ths[j].Text;

                    IList<IWebElement> tds = elems[i].FindElement(By.ClassName("last")).FindElements(By.TagName("td"));
                    for (j = 0; j < tds.Count; j++) upbit_fee[fee_count++] = tds[j].Text.Replace(",", "");
                }
            }
            string[,] res = new string[2, count];
            for (i = 0; i < count; i++)
            {
                res[0, i] = upbit_withdraw[i];
                res[1, i] = upbit_fee[i];
            }
            return res;
        }
        private string[,] BINANCE_FEE_CHK(int num)
        {
            int i = 0;
            int count = 0;
            string[,] binance = new string[2, num];
            DRIVER.Navigate().GoToUrl("https://www.binance.com/kr/fee/schedule");
            DELAY(100);
            IWebElement table = DRIVER.FindElements(By.ClassName("ant-table-tbody"))[1];
            foreach (var elem in table.FindElements(By.TagName("tr")))
            {
                string fee = elem.FindElements(By.TagName("td"))[3].Text;
                binance[0, count] = elem.FindElements(By.TagName("td"))[0].Text;
                binance[1, count] = fee.Substring(0, fee.IndexOf(" "));
                count++;
            }
            string[,] res = new string[2, count];
            for (i = 0; i < count; i++)
            {
                res[0, i] = binance[0, i];
                res[1, i] = binance[1, i];
            }
            return res;
        }
        private string[,] COIN_OVERLAP_CHK(string[,] upbit, string[,] binance)
        {
            int i = 0;
            int j = 0;
            int count = 0;
            string[,] coin_buff = new string[3, MEMORY_BUFF_SIZE];
            
            for (i = 0; i < upbit.GetLength(1); i++) // upbit binance
            {
                for (j = 0; j < binance.GetLength(1); j++)
                {
                    if ((upbit[0, i] != "IOTA") && (upbit[0, i] != "") && (upbit[0, i] == BINANCE_CONVERT(binance[0, j])))
                    {
                        coin_buff[0, count] = upbit[0, i];
                        coin_buff[1, count] = upbit[1, i];
                        coin_buff[2, count] = binance[1, j];
                        
                        count++;
                    }
                }
            }
            string[,] res = new string[3, count];
            for (i = 0; i < count; i++)
            {
                res[0, i] = coin_buff[0, i];
                res[1, i] = coin_buff[1, i];
                res[2, i] = coin_buff[2, i];
            }
            return res;
        }
        private int MARKET_INDEX(int cell, string market)
        {
            int i = 0;
            for (i = 0; i < dataGridView1.Rows.Count; i++)
                if (dataGridView1.Rows[i].Cells[cell].Value != null)
                    if (market == dataGridView1.Rows[i].Cells[cell].Value.ToString())
                        return i;
            return i;
        }
        private double[] UPBIT_BUY(double money, int hoga_num, string market, int index)
        {
            int i = 0;
            double[] res = new double[2];
            double[,] hoga_set = new double[2, hoga_num];
            for (i = 0; i < hoga_num; i++)
            {
                hoga_set[0, i] = (!market.Contains("KRW")) ? UPBIT_HOGA_SET[1, 0, index, i] : UPBIT_HOGA_SET[0, 0, index, i];
                hoga_set[1, i] = (!market.Contains("KRW")) ? UPBIT_HOGA_SET[1, 2, index, i] : UPBIT_HOGA_SET[0, 2, index, i];
            }
            res[0] = money; res[1] = 0;
            for (i = 0; i < hoga_num; i++)
            {
                if (res[0] < (hoga_set[0, i] * hoga_set[1, i]))
                {
                    res[1] += res[0] / hoga_set[0, i];
                    res[0] = 0;
                    break;
                }
                else
                {
                    res[1] += hoga_set[1, i];
                    res[0] -= hoga_set[0, i] * hoga_set[1, i];
                }
            }
            res[1] *= (market.Contains("KRW")) ? (1 - UPBIT_KRW_FEE) : (1 - UPBIT_TRADE_FEE);
            return res;
        }
        private double[] UPBIT_SELL(double amount, int hoga_num, string market, int index, double reg_amount)
        {
            int i = 0;
            double[] res = new double[2];
            double[,] hoga_set = new double[2, hoga_num];
            for (i = 0; i < hoga_num; i++)
            {
                hoga_set[0, i] = (!market.Contains("KRW")) ? UPBIT_HOGA_SET[1, 1, index, i] : UPBIT_HOGA_SET[0, 1, index, i];
                hoga_set[1, i] = (!market.Contains("KRW")) ? UPBIT_HOGA_SET[1, 3, index, i] : UPBIT_HOGA_SET[0, 3, index, i];
            }
            for (i = 0; i < HOGA_NUM; i++) // 이전구매물량소진
            {
                if (reg_amount < hoga_set[1, i])
                {
                    hoga_set[1, i] -= reg_amount;
                    reg_amount = 0;
                    break;
                }
                else
                {
                    reg_amount -= hoga_set[1, i];
                    hoga_set[1, i] = 0;
                }
            }
            res[0] = amount; res[1] = 0;
            for (i = 0; i < hoga_num; i++)
            {
                if (res[0] < hoga_set[1, i])
                {
                    res[1] += hoga_set[0, i] * res[0];
                    res[0] = 0;
                    break;
                }
                else
                {
                    res[1] += hoga_set[0, i] * hoga_set[1, i];
                    res[0] -= hoga_set[1, i];
                }
            }
            res[1] *= (!market.Contains("KRW")) ? (1 - UPBIT_TRADE_FEE) : (1 - UPBIT_KRW_FEE);
            return res;
        }
        private double[] BINANCE_BUY(double[,] hoga_set, double money, int hoga_num)
        {
            int i = 0;
            double[] res = new double[2];
            res[0] = money;
            for (i = 0; i < hoga_num; i++)
            {
                if (res[0] < (hoga_set[0, i] * hoga_set[2, i]))
                {
                    res[1] += res[0] / hoga_set[0, i];
                    res[0] = 0;
                    break;
                }
                else
                {
                    res[1] += hoga_set[2, i];
                    res[0] -= hoga_set[0, i] * hoga_set[2, i];
                }
            }
            res[1] *= (1 - BINANCE_TRADE_FEE);
            return res;
        }
        private double[] BINANCE_SELL(double[,] hoga_set, double amount, int hoga_num, double reg_amount)
        {
            int i = 0;
            double[] res = new double[2];
            for (i = 0; i < HOGA_NUM; i++) // 이전구매물량소진
            {
                if (reg_amount < hoga_set[3, i])
                {
                    hoga_set[3, i] -= reg_amount;
                    reg_amount = 0;
                    break;
                }
                else
                {
                    reg_amount -= hoga_set[3, i];
                    hoga_set[3, i] = 0;
                }
            }
            res[0] = amount;
            for (i = 0; i < hoga_num; i++)
            {
                if (res[0] < hoga_set[3, i])
                {
                    res[1] += hoga_set[1, i] * res[0];
                    res[0] = 0;
                    break;
                }
                else
                {
                    res[1] += hoga_set[1, i] * hoga_set[3, i];
                    res[0] -= hoga_set[3, i];
                }
            }
            res[1] *= (1 - BINANCE_TRADE_FEE);
            return res;
        }
        private int[] BEST_SELECT(double[,] data_set, bool[] upbit_select, bool[] upbit_output_select, bool[] binance_select, bool[] binance_output_select)
        {
            int i = 0;
            int j = 0;
            int[] select_set = new int[8];
            string[,] market = new string[4, dataGridView1.Rows.Count];
            for (i = 0; i < dataGridView1.Rows.Count; i++) for (j = 0; j < 4; j++) if (dataGridView1.Rows[i].Cells[j + 1].Value != null) market[j, i] = dataGridView1.Rows[i].Cells[j + 1].Value.ToString();

            for (j = 0; j < SORT_NUM; j++)
            {
                GRID0[0, j] = "0";
                GRID1[0, j] = "0";
                GRID2[0, j] = "0";
                GRID3[0, j] = "0";
                GRID4[0, j] = "0";
                GRID5[0, j] = "0";
                GRID6[0, j] = "0";
                GRID7[0, j] = "0";
                // market[0, i]KRW-COIN, market[1, i]BTC-COIN, market[2, i]USDT-COIN, market[3, i]BTC-COIN
                for (i = 0; i < dataGridView1.Rows.Count; i++)
                {
                    bool chk = true;
                    for (int x = 0; x < j; x++) if (i.ToString() == GRID0[2, x]) chk = false; // U KCK U
                    if ((chk) && (Convert.ToDouble(GRID0[0, j]) < data_set[0, i]))
                    {
                        GRID0[0, j] = data_set[0, i].ToString();
                        GRID0[1, j] = (upbit_select[i]) ? market[1, i] : market[0, i];
                        GRID0[2, j] = i.ToString();
                        GRID0[3, j] = (upbit_select[i]) ? market[0, i] : market[1, i];
                        if (j == 0) select_set[0] = i;
                    }
                    chk = true;
                    for (int x = 0; x < j; x++) if (i.ToString() == GRID1[2, x]) chk = false; // U KCU B
                    if ((chk) && (Convert.ToDouble(GRID1[0, j]) < data_set[1, i]))
                    {
                        GRID1[0, j] = data_set[1, i].ToString();
                        GRID1[1, j] = (upbit_select[i]) ? market[1, i] : market[0, i];
                        GRID1[2, j] = i.ToString();
                        GRID1[3, j] = (upbit_output_select[i]) ? market[3, i] : market[2, i];
                        if (j == 0) select_set[1] = i;
                    }
                    chk = true;
                    for (int x = 0; x < j; x++) if (i.ToString() == GRID2[2, x]) chk = false; // U KCB B
                    if ((chk) && (Convert.ToDouble(GRID2[0, j]) < data_set[2, i]))
                    {
                        GRID2[0, j] = data_set[2, i].ToString();
                        GRID2[1, j] = (upbit_select[i]) ? market[1, i] : market[0, i];
                        GRID2[2, j] = i.ToString();
                        GRID2[3, j] = market[3, i];
                        if (j == 0) select_set[2] = i;
                    }
                    chk = true;
                    for (int x = 0; x < j; x++) if (i.ToString() == GRID3[2, x]) chk = false; // U BCB B
                    if ((chk) && (Convert.ToDouble(GRID3[0, j]) < data_set[3, i]))
                    {
                        GRID3[0, j] = data_set[3, i].ToString();
                        GRID3[1, j] = market[1, i];
                        GRID3[2, j] = i.ToString();
                        GRID3[3, j] = market[3, i];
                        if (j == 0) select_set[3] = i;
                    }
                    chk = true;
                    for (int x = 0; x < j; x++) if (i.ToString() == GRID4[2, x]) chk = false; // B UCU B
                    if ((chk) && (Convert.ToDouble(GRID4[0, j]) < data_set[4, i]))
                    {
                        GRID4[0, j] = data_set[4, i].ToString();
                        GRID4[1, j] = (binance_select[i]) ? market[3, i] : market[2, i];
                        GRID4[2, j] = i.ToString();
                        GRID4[3, j] = (binance_select[i]) ? market[2, i] : market[3, i];
                        if (j == 0) select_set[4] = i;
                    }
                    chk = true;
                    for (int x = 0; x < j; x++) if (i.ToString() == GRID5[2, x]) chk = false; // B UCK U
                    if ((chk) && (Convert.ToDouble(GRID5[0, j]) < data_set[5, i]))
                    {
                        GRID5[0, j] = data_set[5, i].ToString();
                        GRID5[1, j] = (binance_select[i]) ? market[3, i] : market[2, i];
                        GRID5[2, j] = i.ToString();
                        GRID5[3, j] = (binance_output_select[i]) ? market[1, i] : market[0, i];
                        if (j == 0) select_set[5] = i;
                    }
                    chk = true;
                    for (int x = 0; x < j; x++) if (i.ToString() == GRID6[2, x]) chk = false; // B UCB U
                    if ((chk) && (Convert.ToDouble(GRID6[0, j]) < data_set[6, i]))
                    {
                        GRID6[0, j] = data_set[6, i].ToString();
                        GRID6[1, j] = (binance_select[i]) ? market[3, i] : market[2, i];
                        GRID6[2, j] = i.ToString();
                        GRID6[3, j] = market[1, i];
                        if (j == 0) select_set[6] = i;
                    }
                    chk = true;
                    for (int x = 0; x < j; x++) if (i.ToString() == GRID7[2, x]) chk = false; // B BCB U
                    if ((chk) && (Convert.ToDouble(GRID7[0, j]) < data_set[7, i]))
                    {
                        GRID7[0, j] = data_set[7, i].ToString();
                        GRID7[1, j] = market[3, i];
                        GRID7[2, j] = i.ToString();
                        GRID7[3, j] = market[1, i];
                        if (j == 0) select_set[7] = i;
                    }
                }
            }
            return select_set;
        }
        private double AMOUNT_CHK(DataGridView d, string coin)
        {
            int i = 0;
            double res = 0;
            for (i = 0; i < d.Rows.Count; i++)
                if ((d.Rows[i].Cells[4].Value != null) && (d.Rows[i].Cells[4].Value.ToString() == coin))
                    res += Convert.ToDouble(d.Rows[i].Cells[5].Value);
            return res;
        }
        private string[] INDEX_TAB(string st)
        {
            int i = 0;
            int num = 0;
            string[] data = new string[100];
            while (st.Contains("	"))
            {
                data[num] = st.Substring(0, st.IndexOf("	"));
                st = TEXT_CUT(st, "	");
                num++;
            }
            data[num++] = st;
            string[] res = new string[num];
            for (i = 0; i < num; i++) res[i] = data[i];
            return res;
        }
        private double COIN_TO_MONEY(string coin, double amount)
        {
            int i = 0;
            double money = 0;
            if (coin == "KRW")
            {
                money = amount;
            }
            else if (coin == "USDT")
            {
                money = amount * Convert.ToDouble(textBox32.Text);
            }
            else
            {
                for (i = 0; i < dataGridView1.Rows.Count; i++)
                {
                    if (coin == dataGridView1.Rows[i].Cells[0].Value.ToString())
                    {
                        if (dataGridView1.Rows[i].Cells[1].Value != null) money = amount * Convert.ToDouble(dataGridView1.Rows[i].Cells[8].Value);
                        else money = amount * Convert.ToDouble(dataGridView1.Rows[i].Cells[10].Value) * Convert.ToDouble(dataGridView1.Rows[0].Cells[8].Value);
                        break;
                    }
                }
            }
            return money;
        }
        private double UPBIT_HOGA_LIMIT(double hoga)
        {
            double val = 0;
            if (hoga >= 2000000) hoga = 1000;
            else if ((hoga < 2000000) && (hoga >= 1000000)) hoga = 500;
            else if ((hoga < 2000000) && (hoga >= 1000000)) hoga = 100;
            else if ((hoga < 1000000) && (hoga >= 500000)) hoga = 50;
            else if ((hoga < 100000) && (hoga >= 10000)) hoga = 10;
            else if ((hoga < 10000) && (hoga >= 1000)) hoga = 5;
            else if ((hoga < 1000) && (hoga >= 100)) hoga = 1;
            else if ((hoga < 100) && (hoga >= 10)) hoga = 0.1;
            else if (hoga < 10) hoga = 0.01;
            return val;
        }
        private void UPBIT_BANK_CHK()
        {
            // UPBIT
            int i = 0;
            int j = 0;
            string[] order_set = new string[10];
            string[,] upbit_bank = UPBIT_REQUEST_BANK();
            for (i = 0; i < upbit_bank.GetLength(1); i++)
            {
                bool chk = false;
                for (j = 0; j < dataGridView1.Rows.Count; j++) if (dataGridView1.Rows[j].Cells[0].Value.ToString() == upbit_bank[0, i]) chk = true;
                if (chk)
                {
                    order_set[0] = "보유";
                    order_set[1] = "";
                    order_set[2] = "";
                    order_set[3] = "";
                    order_set[4] = upbit_bank[0, i];
                    order_set[5] = upbit_bank[1, i];
                    order_set[6] = "0";
                    order_set[7] = "";
                    order_set[8] = "0";
                    order_set[9] = "0";
                    AddGridData3(order_set, 0);
                }
            }
        }
        private void BINANCE_BANK_CHK()
        {
            // BINANCE
            int i = 0;
            int j = 0;
            string[] order_set = new string[10];
            string[,] binance_bank = BINANCE_REQUEST_BANK();
            for (i = 0; i < binance_bank.GetLength(1); i++)
            {
                bool chk = false;
                for (j = 0; j < dataGridView1.Rows.Count; j++) if (dataGridView1.Rows[j].Cells[0].Value.ToString() == BINANCE_CONVERT(binance_bank[0, i])) chk = true;
                if (chk)
                {
                    order_set[0] = "보유";
                    order_set[1] = "";
                    order_set[2] = "";
                    order_set[3] = "";
                    order_set[4] = binance_bank[0, i];
                    order_set[5] = binance_bank[1, i];
                    order_set[6] = "0";
                    order_set[7] = "";
                    order_set[8] = "0";
                    order_set[9] = "0";
                    AddGridData4(order_set, 0);
                }
            }
        }
        private string[] GRID_DATA(DataGridView d, int index)
        {
            int i = 0;
            string[] res = new string[d.ColumnCount];
            for (i = 0; i < d.ColumnCount; i++) if (d.Rows[index].Cells[i].Value != null) res[i] = d.Rows[index].Cells[i].Value.ToString(); else res[i] = null;
            return res;
        }
        private int GRID1_INDEX(string txt, int j)
        {
            int i = 0;
            for (i = 0; i < dataGridView1.Rows.Count; i++)
                if ((dataGridView1.Rows[i].Cells[j].Value != null) && (dataGridView1.Rows[i].Cells[j].Value.ToString() == txt))
                    break;
            return i;
        }
        private int GRID_ROW_INDEX(DataGridView d, string txt, int j)
        {
            int i = 0;
            for (i = 0; i < d.Rows.Count; i++)
                if ((d.Rows[i].Cells[j].Value != null) && (d.Rows[i].Cells[j].Value.ToString() == txt))
                    break;
            return i;
        }
        private int GRID6_INDEX(string txt)
        {
            int i = 0;
            for (i = 0; i < dataGridView6.Rows.Count; i++)
                if ((dataGridView6.Rows[i].Cells[0].Value != null) && (dataGridView6.Rows[i].Cells[0].Value.ToString() == txt))
                    break;
            return i;
        }
        private double UPBIT_BENEFIT_CHK(double base_money, double money, string market_buy, string market_sell, string have_coin, double have_amount, double[,] binance_btc_hoga, double[,] binance_hoga, double reg_amount)
        {
            // 원금, 구매금액, 구매마켓, 판매마켓, 보유코인, 보유코인갯수, 바이낸스BTC호가, 바이낸스호가, reg_amount
            double res = 0;
            double[] buy = new double[2];
            double[] sell = new double[2];
            double krwusdt = Convert.ToDouble(textBox2.Text) / ((Convert.ToDouble(textBox5.Text) + Convert.ToDouble(textBox6.Text)) / 2);
            bool upbit_krw_market = (market_buy.Contains("KRW-")) ? true : false;
            int index = (upbit_krw_market) ? GRID1_INDEX(market_buy, 1) : GRID1_INDEX(market_buy, 2);
            string target_coin = market_buy.Replace("KRW-", "").Replace("BTC-", "");
            buy[0] = 0; buy[1] = money;
            if (have_coin == "BTC")
            {
                buy = UPBIT_BUY(buy[1], HOGA_NUM, "KRW-BTC", 0);
                buy[1] += have_amount;
            }
            if (buy[0] == 0)
            {
                buy = UPBIT_BUY(buy[1], HOGA_NUM, market_buy, index);
                if (target_coin == have_coin) buy[1] += have_amount;
            }
            if (buy[0] == 0)
            {
                index = GRID_ROW_INDEX(dataGridView9, target_coin, 0);
                sell[0] = 0;
                if (dataGridView9.Rows[index].Cells[1].Value.ToString() != "error") sell[1] = buy[1] - Convert.ToDouble(dataGridView9.Rows[index].Cells[1].Value); else return 0;
                if (sell[0] == 0) sell = BINANCE_SELL(binance_hoga, sell[1], HOGA_NUM, reg_amount);
                if ((sell[0] == 0) && (!market_sell.Contains("USDT"))) sell = BINANCE_SELL(binance_btc_hoga, sell[1], HOGA_NUM, 0);
                if (sell[0] == 0) res = Math.Round(((sell[1] * krwusdt) - base_money) * 100 / base_money, 2);
            }

            if ((buy[0] != 0) || (sell[0] != 0)) res = 0;
            return res;
        }
        private double BINANCE_BENEFIT_CHK(double base_money, double money, string market_buy, string market_sell, string have_coin, double have_amount, double[,] binance_btc_hoga, double[,] binance_hoga, double reg_amount)
        {
            double res = 0;
            double[] buy = new double[2];
            double[] sell = new double[2];
            double krwusdt = Convert.ToDouble(textBox2.Text) / ((Convert.ToDouble(textBox5.Text) + Convert.ToDouble(textBox6.Text)) / 2);
            bool upbit_usdt_market = (market_sell.Contains("KRW-")) ? true : false;
            int index = (upbit_usdt_market) ? GRID1_INDEX(market_sell, 1) : GRID1_INDEX(market_sell, 2);
            bool binance_usdt_market = (market_buy.Contains("USDT")) ? true : false;
            string target_coin = (market_buy.Contains("USDT")) ? market_buy.Replace("USDT", "") : market_buy.Replace("BTC", "");
            buy[0] = 0; buy[1] = money;
            if (have_coin == "BTC")
            {
                buy = BINANCE_BUY(binance_btc_hoga, buy[1], HOGA_NUM);
                buy[1] += have_amount;
            }
            if (buy[0] == 0)
            {
                buy = BINANCE_BUY(binance_hoga, buy[1], HOGA_NUM);
                if (target_coin == have_coin) buy[1] += have_amount;
            }
            if (buy[0] == 0)
            {
                sell[0] = 0;
                int index2 = GRID_ROW_INDEX(dataGridView9, BINANCE_CONVERT(target_coin), 0);
                if (dataGridView9.Rows[index2].Cells[2].Value.ToString() != "error") sell[1] = buy[1] - Convert.ToDouble(dataGridView9.Rows[index2].Cells[2].Value); else return 0;
                if (sell[0] == 0) sell = UPBIT_SELL(sell[1], HOGA_NUM, market_sell, index, reg_amount);
                if ((sell[0] == 0) && (!upbit_usdt_market)) sell = UPBIT_SELL(sell[1], HOGA_NUM, "KRW-BTC", 0, 0);
                if (sell[0] == 0) res = Math.Round((sell[1] - (base_money * krwusdt)) * 100 / (base_money * krwusdt), 2);
            }

            if ((buy[0] != 0) || (sell[0] != 0)) res = 0;
            return res;
        }
        private int MIN_FLOAT(double f)
        {
            int i = 0;
            if (f >= 1) i = 0;
            else if (f >= 0.1) i = 1;
            else if (f >= 0.01) i = 2;
            else if (f >= 0.001) i = 3;
            else if (f >= 0.0001) i = 4;
            else if (f >= 0.00001) i = 5;
            else if (f >= 0.000001) i = 6;
            else if (f >= 0.0000001) i = 7;
            else if (f >= 0.00000001) i = 8;
            return i;
        }

        // BUTTON--------------------------------------------------------------------------
        private void button18_Click(object sender, EventArgs e)
        {
            SetText1("Initialize\r\n");

            int i = 0;
            string filename = @"_data\grid1.txt";
            if (File.Exists(filename)) File.Delete(filename);
            filename = @"_data\grid9.txt";
            if (File.Exists(filename)) File.Delete(filename);
            filename = @"_data\grid6.txt";
            if (File.Exists(filename)) File.Delete(filename);
            filename = @"_data\grid7.txt";
            if (File.Exists(filename)) File.Delete(filename);

            string[,] addr1 = UPBIT_REQUEST_전체입금주소확인();
            SetText1("upbit deposit addr\r\n");
            string[,] addr2 = BINANCE_REQUEST_입금주소확인(addr1);
            SetText1("binance deposit addr\r\n");
            string[] addr = new string[addr2.GetLength(1)];
            for (i = 0; i < addr2.GetLength(1); i++)
            {
                string[] upbit_coin_set = UPBIT_REQUEST_출금가능정보(addr2[0, i]);
                addr2[1, i] = upbit_coin_set[0];
                addr[i] = addr2[0, i] + "	" + addr2[1, i] + "	" + addr2[2, i] + "	" + addr2[3, i] + "	" + addr2[4, i] + "	" + addr2[5, i] + "	" + addr2[6, i] + "	" + upbit_coin_set[1] + "	" + "	" + "900";
                DELAY(100);
            }
            SetText1("upbit coin info\r\n");
            addr = BINANCE_REQUEST_코인정보(addr);
            filename = @"_data\grid9.txt";
            for (i = 0; i < addr.Length; i++) FILEWRITE(filename, addr[i]);
            GRIDINIT9(addr);
            SetText1("binance coin info\r\n");

            string[] coin_set = new string[addr2.GetLength(1)];
            for (i = 0; i < addr2.GetLength(1); i++) coin_set[i] = addr2[0, i];
            string[,] market_set1 = UPBIT_COIN_LISTUP(coin_set);
            string[,] market_set2 = BINANCE_COIN_LISTUP(coin_set);
            string[,] grid1_set = new string[5, coin_set.Length];
            string[] grid1 = new string[coin_set.Length];
            for (i = 0; i < coin_set.Length; i++)
            {
                grid1[i] = coin_set[i] + "	" + market_set1[0, i] + "	" + market_set1[1, i] + "	" + market_set2[0, i] + "	" + market_set2[1, i];

                grid1_set[0, i] = coin_set[i];
                grid1_set[1, i] = market_set1[0, i];
                grid1_set[2, i] = market_set1[1, i];
                grid1_set[3, i] = market_set2[0, i];
                grid1_set[4, i] = market_set2[1, i];
            }
            filename = @"_data\grid1.txt";
            for (i = 0; i < grid1.Length; i++) FILEWRITE(filename, grid1[i]);
            GRIDINIT1(grid1);
            SetText1("all market info\r\n");

            string[,] market1 = UPBIT_REQUEST_마켓정보(market_set1);
            string[] upbit_market = new string[market1.GetLength(1)];
            for (i = 0; i < market1.GetLength(1); i++) upbit_market[i] = market1[0, i] + "	" + market1[1, i] + "	" + market1[2, i] + "	" + market1[3, i] + "	" + market1[4, i];
            filename = @"_data\grid6.txt";
            for (i = 0; i < upbit_market.Length; i++) FILEWRITE(filename, upbit_market[i]);
            GRIDINIT6(upbit_market);
            SetText1("upbit market info\r\n");

            string[,] market2 = BINANCE_REQUEST_마켓정보(market_set2);
            string[] binance_market = new string[market2.GetLength(1)];
            for (i = 0; i < market2.GetLength(1); i++) binance_market[i] = market2[0, i] + "	" + market2[1, i] + "	" + market2[2, i] + "	" + market2[3, i] + "	" + market2[4, i];
            filename = @"_data\grid7.txt";
            for (i = 0; i < binance_market.Length; i++) FILEWRITE(filename, binance_market[i]);
            GRIDINIT7(binance_market);
            SetText1("binance market info\r\n");

            SetText1("Initialize done " + addr1.GetLength(1) + " " + addr2.GetLength(1) + " " + dataGridView9.RowCount.ToString() + "\r\n");
        }
        private void button2_Click(object sender, EventArgs e)
        {
            int i = 0;
            int index = 0;
            string[] data = new string[12];

            // 잔고현황
            dataGridView3.Rows.Clear();
            UPBIT_BANK_CHK();
            dataGridView4.Rows.Clear();
            BINANCE_BANK_CHK();

            // 입금현황
            for (i = 0; i < dataGridView9.RowCount; i++)
            {
                // [0]ID, [1]코인, [2]TXID, [3]상태, [4]생성시간, [5]종료시간, [6]입금갯수, [7]수수료
                string[,] res = UPBIT_REQUEST_입금대기확인(dataGridView9.Rows[i].Cells[0].Value.ToString());
                for (int j = 0; j < res.GetLength(1); j++)
                {
                    if (res[3, j] == "PROCESSING")
                    {
                        index = GRID_ROW_INDEX(dataGridView1, res[1, j], 0);
                        data[0] = "입금";
                        if ((dataGridView1.Rows[index].Cells[1].Value != null) && (dataGridView1.Rows[index].Cells[1].Value.ToString() != ""))
                            data[1] = dataGridView1.Rows[index].Cells[1].Value.ToString();
                        else data[1] = dataGridView1.Rows[index].Cells[2].Value.ToString();
                        data[4] = res[1, j];
                        data[5] = res[6, j];
                        data[11] = res[2, j];
                        AddGridData3(data, 0);
                    }
                }
                DELAY(100);
            }
            var depositHistory = BINANCE_CLIENT.GetDepositHistory();
            if (depositHistory.Success)
            {
                for (i = 0; i < depositHistory.Data.List.Count; i++)
                {
                    string[] res = new string[6];
                    res[0] = depositHistory.Data.List[i].Status.ToString();
                    res[1] = depositHistory.Data.List[i].Asset;
                    res[2] = depositHistory.Data.List[i].TransactionId;
                    res[3] = depositHistory.Data.List[i].Amount.ToString();
                    res[4] = depositHistory.Data.List[i].Address;
                    res[5] = depositHistory.Data.List[i].InsertTime.ToString();
                    if (res[0] == "Pending")
                    {
                        index = GRID_ROW_INDEX(dataGridView1, res[1], 0);
                        data[0] = "입금";
                        if ((dataGridView1.Rows[index].Cells[3].Value != null) && (dataGridView1.Rows[index].Cells[3].Value.ToString() != ""))
                            data[1] = dataGridView1.Rows[index].Cells[3].Value.ToString();
                        else data[1] = dataGridView1.Rows[index].Cells[4].Value.ToString();
                        data[4] = res[1];
                        data[5] = res[3];
                        data[11] = res[2];
                        AddGridData4(data, 0);
                    }
                }
            }

            SetText1("processing & pending chk done\r\n");
        }
        private void button1_Click(object sender, EventArgs e)
        {
            // API
            if (button1.BackColor == C_20)
            {
                SERVER = true;
                button1.BackColor = Color.Green;
                button1.ForeColor = Color.White;
                SetText16(DateTime.Now.ToString());
                TIMERTHREAD = new System.Threading.Timer(CallBack);
                TIMERTHREAD.Change(0, 1000);
                UPBIT_CLIENT.Connect();
                UPBIT_CLIENT_BTC.Connect(); DELAY(200); // UPBIT ORDERBOOK
                int krw_count = 0;
                int btc_count = 0;
                string[] code_krw = new string[dataGridView1.Rows.Count];
                string[] code_btc = new string[dataGridView1.Rows.Count];
                for (int i = 0; i < dataGridView1.Rows.Count; i++) if (dataGridView1.Rows[i].Cells[1].Value != null) { code_krw[krw_count++] = dataGridView1.Rows[i].Cells[1].Value.ToString(); }
                for (int i = 0; i < dataGridView1.Rows.Count; i++) if (dataGridView1.Rows[i].Cells[2].Value != null) { code_btc[btc_count++] = dataGridView1.Rows[i].Cells[2].Value.ToString(); }
                string[] code_k = new string[krw_count];
                string[] code_b = new string[btc_count];
                for (int i = 0; i < krw_count; i++) code_k[i] = code_krw[i];
                for (int i = 0; i < btc_count; i++) code_b[i] = code_btc[i];
                UPBIT_CLIENT_BTC.Send(UPBIT_REQUEST_DATA("{WEBSOCKET_TICKET}_btc", 2, code_b));
                UPBIT_CLIENT.Send(UPBIT_REQUEST_DATA("{WEBSOCKET_TICKET}_krw", 2, code_k));

                BINANCE_TD = new Thread(BINANCE_ORDERBOOK); BINANCE_TD.Start(); // BINANCE ORDERBOOK
                DELAY(100);
                CHART_TD = new Thread(CHART_UPDATE); CHART_TD.Start(); // CHART UPDATE
                while (STATE < 1) DELAY(100);
                SORT1_TD = new Thread(SORT_STEP1); SORT1_TD.Start();
                while (STATE < 2) DELAY(100);
                SORT2_TD = new Thread(SORT_STEP2); SORT2_TD.Start();
            }
            else
            {
                SORT = false;
                SERVER = false;
                button1.BackColor = C_20;
                button1.ForeColor = C_CEN;
                UPBIT_CLIENT.Close();
                UPBIT_CLIENT_BTC.Close();
                TIMERTHREAD.Change(Timeout.Infinite, Timeout.Infinite);
            }
        }
        private void button4_Click(object sender, EventArgs e)
        {
            // TRADE
            if (SERVER && (button4.BackColor == C_20))
            {
                SORT = true;
                button4.BackColor = Color.Green;
                button4.ForeColor = Color.White;
                while (STATE < 3) DELAY(100);
                SetText24(textBox11.Text);
                TRADE_UPBIT_TD = new Thread(UPBIT_REAL_TRADE); TRADE_UPBIT_TD.Start();
                TRADE_BINANCE_TD = new Thread(BINANCE_REAL_TRADE); TRADE_BINANCE_TD.Start();
            }
            else
            {
                SORT = false;
                button4.BackColor = C_20;
                button4.ForeColor = C_CEN;
            }
        }
        
        // INVOKE TEXT(DISPLAY)
        public delegate void SetTextCallback(string text);
        private void SetText1(string text)
        {
            if (this.textBox1.InvokeRequired) { SetTextCallback d = new SetTextCallback(SetText1); this.Invoke(d, new object[] { text }); }
            else this.textBox1.AppendText(text);
        }
        private void SetText3(string text)
        {
            if (this.textBox3.InvokeRequired) { SetTextCallback d = new SetTextCallback(SetText3); this.Invoke(d, new object[] { text }); }
            else this.textBox3.Text = text;
        }
        private void SetText4(string text)
        {
            if (this.textBox4.InvokeRequired) { SetTextCallback d = new SetTextCallback(SetText4); this.Invoke(d, new object[] { text }); }
            else this.textBox4.Text = text;
        }
        private void SetText5(string text)
        {
            if (this.textBox5.InvokeRequired) { SetTextCallback d = new SetTextCallback(SetText5); this.Invoke(d, new object[] { text }); }
            else this.textBox5.Text = text;
        }
        private void SetText6(string text)
        {
            if (this.textBox6.InvokeRequired) { SetTextCallback d = new SetTextCallback(SetText6); this.Invoke(d, new object[] { text }); }
            else this.textBox6.Text = text;
        }
        private void SetText7(string text)
        {
            if (this.textBox7.InvokeRequired) { SetTextCallback d = new SetTextCallback(SetText7); this.Invoke(d, new object[] { text }); }
            else this.textBox7.Text = text;
        }
        private void SetText8(string text)
        {
            if (this.textBox8.InvokeRequired) { SetTextCallback d = new SetTextCallback(SetText8); this.Invoke(d, new object[] { text }); }
            else this.textBox8.Text = text;
        }
        private void SetText9(string text)
        {
            if (this.textBox9.InvokeRequired) { SetTextCallback d = new SetTextCallback(SetText9); this.Invoke(d, new object[] { text }); }
            else this.textBox9.Text = text;
        }
        private void SetText10(string text)
        {
            if (this.textBox10.InvokeRequired) { SetTextCallback d = new SetTextCallback(SetText10); this.Invoke(d, new object[] { text }); }
            else this.textBox10.Text = text;
        }
        private void SetText11(string text)
        {
            if (this.textBox11.InvokeRequired) { SetTextCallback d = new SetTextCallback(SetText11); this.Invoke(d, new object[] { text }); }
            else this.textBox11.Text = text;
        }
        private void SetText12(string text)
        {
            if (this.textBox12.InvokeRequired) { SetTextCallback d = new SetTextCallback(SetText12); this.Invoke(d, new object[] { text }); }
            else this.textBox12.Text = text;
        }
        private void SetText13(string text)
        {
            if (this.textBox13.InvokeRequired) { SetTextCallback d = new SetTextCallback(SetText13); this.Invoke(d, new object[] { text }); }
            else this.textBox13.Text = text;
        }
        private void SetText14(string text)
        {
            if (this.textBox14.InvokeRequired) { SetTextCallback d = new SetTextCallback(SetText14); this.Invoke(d, new object[] { text }); }
            else this.textBox14.Text = text;
        }
        private void SetText15(string text)
        {
            if (this.textBox15.InvokeRequired) { SetTextCallback d = new SetTextCallback(SetText15); this.Invoke(d, new object[] { text }); }
            else this.textBox15.Text = text;
        }
        private void SetText16(string text)
        {
            if (this.textBox16.InvokeRequired) { SetTextCallback d = new SetTextCallback(SetText16); this.Invoke(d, new object[] { text }); }
            else this.textBox16.Text = text;
        }
        private void SetText17(string text)
        {
            if (this.textBox17.InvokeRequired) { SetTextCallback d = new SetTextCallback(SetText17); this.Invoke(d, new object[] { text }); }
            else this.textBox17.Text = text;
        }
        private void SetText18(string text)
        {
            if (this.textBox18.InvokeRequired) { SetTextCallback d = new SetTextCallback(SetText18); this.Invoke(d, new object[] { text }); }
            else this.textBox18.Text = text;
        }
        private void SetText21(string text)
        {
            if (this.textBox21.InvokeRequired) { SetTextCallback d = new SetTextCallback(SetText21); this.Invoke(d, new object[] { text }); }
            else this.textBox21.AppendText(text);
        }
        private void SetText24(string text)
        {
            if (this.textBox24.InvokeRequired) { SetTextCallback d = new SetTextCallback(SetText24); this.Invoke(d, new object[] { text }); }
            else this.textBox24.Text = text;
        }
        private void SetText29(string text)
        {
            if (this.textBox29.InvokeRequired) { SetTextCallback d = new SetTextCallback(SetText29); this.Invoke(d, new object[] { text }); }
            else this.textBox29.AppendText(text);
        }
        private void SetText30(string text)
        {
            if (this.textBox30.InvokeRequired) { SetTextCallback d = new SetTextCallback(SetText30); this.Invoke(d, new object[] { text }); }
            else this.textBox30.Text = text;
        }
        private void SetText31(string text)
        {
            if (this.textBox31.InvokeRequired) { SetTextCallback d = new SetTextCallback(SetText31); this.Invoke(d, new object[] { text }); }
            else this.textBox31.Text = text;
        }
        private void SetText32(string text)
        {
            if (this.textBox32.InvokeRequired) { SetTextCallback d = new SetTextCallback(SetText32); this.Invoke(d, new object[] { text }); }
            else this.textBox32.Text = text;
        }
        public delegate void SetGridDataCallback(string[,] data, int x, int y);
        public delegate void ColorGridDataCallback(bool chk, int i);
        public delegate void DoubleGridDataCallback(double[,] data, int i, int j, bool[] upbit_select, bool[] binance_select, int[] select_set);
        public delegate void SetGridData2Callback(string[,] data);
        public delegate void AddGridDataCallback(string[] data, int sel);
        public delegate void RemoveGridDataCallback(int i);
        public delegate void CellGridDataCallback(string data, int i, int j);

        private void SetGridData1(string[,] data, int x, int y)
        {
            if (this.dataGridView1.InvokeRequired)
            {
                SetGridDataCallback d = new SetGridDataCallback(SetGridData1);
                this.Invoke(d, new object[] { data, x, y });
            }
            else
            {
                int i = 0;
                int j = 0;
                Double[] val = new Double[4];
                for (i = 0; i < data.GetLength(1); i++)
                {
                    for (j = x; j < y; j++)
                    {
                        val[j - x] = Convert.ToDouble(dataGridView1.Rows[i].Cells[j].Value);
                        if(Convert.ToDouble(data[j - x, i]) > val[j - x]) dataGridView1.Rows[i].Cells[j].Style.ForeColor = C_UP;
                        else if (Convert.ToDouble(data[j - x, i]) < val[j - x]) dataGridView1.Rows[i].Cells[j].Style.ForeColor = C_DOWN;
                        else dataGridView1.Rows[i].Cells[j].Style.ForeColor = C_CEN;
                        dataGridView1.Rows[i].Cells[j].Value = data[j - x, i];
                    }
                }
            }
        }
        private void ColorGridData1(bool chk, int i)
        {
            if (this.dataGridView1.InvokeRequired)
            {
                ColorGridDataCallback d = new ColorGridDataCallback(ColorGridData1);
                this.Invoke(d, new object[] { chk, i });
            }
            else
            {
                dataGridView1.Rows[i].Cells[1].Style.BackColor = (chk) ? C_50 : C_20;
                dataGridView1.Rows[i].Cells[2].Style.BackColor = (!chk) ? C_50 : C_20;
            }
        }
        private void CellGridData1(double[,] data, int x, int y, bool[] upbit_select, bool[] binance_select, int[] select_set)
        {
            if (this.dataGridView1.InvokeRequired)
            {
                DoubleGridDataCallback d = new DoubleGridDataCallback(CellGridData1);
                this.Invoke(d, new object[] { data, x, y, upbit_select, binance_select, select_set });
            }
            else
            {
                int i = 0;
                int j = 0;
                for (i = 0; i < dataGridView1.Rows.Count; i++)
                {
                    dataGridView1.Rows[i].Cells[1].Style.BackColor = (upbit_select[i]) ? C_20 : C_50;
                    dataGridView1.Rows[i].Cells[2].Style.BackColor = (upbit_select[i]) ? C_50 : C_20;
                    dataGridView1.Rows[i].Cells[3].Style.BackColor = (binance_select[i]) ? C_20 : C_50;
                    dataGridView1.Rows[i].Cells[4].Style.BackColor = (binance_select[i]) ? C_50 : C_20;
                    for (j = x; j < y; j++)
                    {
                        dataGridView1.Rows[i].Cells[j].Value = data[j - x, i].ToString();
                        dataGridView1.Rows[i].Cells[j].Style.BackColor = C_20;
                    }
                }
                for (i = 0; i < select_set.Length; i++) dataGridView1.Rows[select_set[i]].Cells[i + 15].Style.BackColor = C_50;
            }
        }
        private void TransGridData1(string data, int i, int j)
        {
            if (this.dataGridView1.InvokeRequired)
            {
                CellGridDataCallback d = new CellGridDataCallback(TransGridData1);
                this.Invoke(d, new object[] { data, i, j });
            }
            else
            {
                dataGridView1.Rows[i].Cells[j].Value = data;
            }
        }
        private void SetGridData2(string[,] data)
        {
            if (this.dataGridView2.InvokeRequired)
            {
                SetGridData2Callback d = new SetGridData2Callback(SetGridData2);
                this.Invoke(d, new object[] { data });
            }
            else
            {
                int i = 0;
                int j = 0;
                int[] index = new int[2];
                double max = 0;
                dataGridView2.Rows.Clear();
                for (i = 0; i < data.GetLength(1); i++)
                {
                    string[] row = new string[dataGridView2.ColumnCount];
                    for (j = 0; j < dataGridView2.ColumnCount; j++) row[j] = data[j, i];
                    dataGridView2.Rows.Add(row);
                    for (j = 1; j < dataGridView2.ColumnCount - 1; j++)
                    {
                        double val = Convert.ToDouble(row[j]);
                        if (val > 0) dataGridView2.Rows[dataGridView2.Rows.Count - 1].Cells[j].Style.ForeColor = Color.FromArgb(150, 70, 70);
                        else dataGridView2.Rows[dataGridView2.Rows.Count - 1].Cells[j].Style.ForeColor = C_DOWN;
                        if (max <= val) { max = val; index[0] = i; index[1] = j; }
                    }
                }
                if (max > 0) dataGridView2.Rows[index[0]].Cells[index[1]].Style.ForeColor = C_UP;
                if (i > 0) dataGridView2.CurrentCell.Selected = false;
                if (dataGridView2.ColumnHeadersDefaultCellStyle.BackColor == C_20) dataGridView2.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(30, 30, 30);
                else dataGridView2.ColumnHeadersDefaultCellStyle.BackColor = C_20;
            }
        }
        private void AddGridData3(string[] data, int sel)
        {
            if (this.dataGridView3.InvokeRequired)
            {
                AddGridDataCallback d = new AddGridDataCallback(AddGridData3);
                this.Invoke(d, new object[] { data, sel });
            }
            else
            {
                dataGridView3.Rows.Add(data);
                if (Convert.ToDouble(data[8]) > 0) dataGridView3.Rows[dataGridView3.Rows.Count - 1].Cells[8].Style.ForeColor = C_UP;
                else dataGridView3.Rows[dataGridView3.Rows.Count - 1].Cells[8].Style.ForeColor = C_DOWN;
                
                //dataGridView3.Rows[dataGridView3.Rows.Count - 1].Cells[1].Style.ForeColor = C_UPBIT;
                //dataGridView3.Rows[dataGridView3.Rows.Count - 1].Cells[2].Style.ForeColor = C_UPBIT;
                dataGridView3.CurrentCell.Selected = false;
            }
        }
        private void RemoveGridData3(int i)
        {
            if (this.dataGridView3.InvokeRequired)
            {
                RemoveGridDataCallback d = new RemoveGridDataCallback(RemoveGridData3);
                this.Invoke(d, new object[] { i });
            }
            else
            {
                dataGridView3.Rows.Remove(dataGridView3.Rows[i]);
                if (dataGridView3.Rows.Count > 0) dataGridView3.CurrentCell.Selected = false;
            }
        }
        private void SetGridData3(string data, int i, int j)
        {
            if (this.dataGridView3.InvokeRequired)
            {
                CellGridDataCallback d = new CellGridDataCallback(SetGridData3);
                this.Invoke(d, new object[] { data, i, j });
            }
            else if (i < dataGridView3.RowCount)
            {
                dataGridView3.Rows[i].Cells[j].Value = data;
                if ((j == 8) || (j == 9))
                {
                    if (data == "X") dataGridView3.Rows[i].Cells[j].Style.ForeColor = C_CEN;
                    else if (Convert.ToDouble(data) > 0) dataGridView3.Rows[i].Cells[j].Style.ForeColor = C_UP;
                    else dataGridView3.Rows[i].Cells[j].Style.ForeColor = C_DOWN;
                }
            }
        }
        private void LineGridData3(string[] data, int sel)
        {
            if (this.dataGridView3.InvokeRequired)
            {
                AddGridDataCallback d = new AddGridDataCallback(LineGridData3);
                this.Invoke(d, new object[] { data, sel });
            }
            else
            {
                int i = 0;
                for (i = 0; i < data.Length; i++)
                    dataGridView3.Rows[sel].Cells[i].Value = data[i];
            }
        }
        private void AddGridData4(String[] data, int sel)
        {
            if (this.dataGridView4.InvokeRequired)
            {
                AddGridDataCallback d = new AddGridDataCallback(AddGridData4);
                this.Invoke(d, new object[] { data, sel });
            }
            else
            {
                dataGridView4.Rows.Add(data);
                if (Convert.ToDouble(data[8]) > 0) dataGridView4.Rows[dataGridView4.Rows.Count - 1].Cells[8].Style.ForeColor = C_UP;
                else dataGridView4.Rows[dataGridView4.Rows.Count - 1].Cells[8].Style.ForeColor = C_DOWN;
                
                //dataGridView4.Rows[dataGridView4.Rows.Count - 1].Cells[1].Style.ForeColor = C_BINANCE;
                //dataGridView4.Rows[dataGridView4.Rows.Count - 1].Cells[2].Style.ForeColor = C_BINANCE;
                dataGridView4.CurrentCell.Selected = false;
            }
        }
        private void RemoveGridData4(int i)
        {
            if (this.dataGridView4.InvokeRequired)
            {
                RemoveGridDataCallback d = new RemoveGridDataCallback(RemoveGridData4);
                this.Invoke(d, new object[] { i });
            }
            else
            {
                dataGridView4.Rows.Remove(dataGridView4.Rows[i]);
                if (dataGridView4.Rows.Count > 0) dataGridView4.CurrentCell.Selected = false;
            }
        }
        private void SetGridData4(string data, int i, int j)
        {
            if (this.dataGridView4.InvokeRequired)
            {
                CellGridDataCallback d = new CellGridDataCallback(SetGridData4);
                this.Invoke(d, new object[] { data, i, j });
            }
            else if (i < dataGridView4.RowCount)
            {
                dataGridView4.Rows[i].Cells[j].Value = data;
                if ((j == 8) || (j == 9))
                {
                    if (data == "X") dataGridView4.Rows[i].Cells[j].Style.ForeColor = C_CEN;
                    else if (Convert.ToDouble(data) > 0) dataGridView4.Rows[i].Cells[j].Style.ForeColor = C_UP;
                    else dataGridView4.Rows[i].Cells[j].Style.ForeColor = C_DOWN;
                }
            }
        }
        private void LineGridData4(string[] data, int sel)
        {
            if (this.dataGridView4.InvokeRequired)
            {
                AddGridDataCallback d = new AddGridDataCallback(LineGridData4);
                this.Invoke(d, new object[] { data, sel });
            }
            else
            {
                int i = 0;
                for (i = 0; i < data.Length; i++)
                    dataGridView4.Rows[sel].Cells[i].Value = data[i];
            }
        }
        private void SetGridData8(string[,] data)
        {
            if (this.dataGridView8.InvokeRequired)
            {
                SetGridData2Callback d = new SetGridData2Callback(SetGridData8);
                this.Invoke(d, new object[] { data });
            }
            else
            {
                int i = 0;
                int j = 0;
                int[] index = new int[2];
                double max = 0;
                dataGridView8.Rows.Clear();
                for (i = 0; i < data.GetLength(1); i++)
                {
                    string[] row = new string[dataGridView8.ColumnCount];
                    for (j = 0; j < dataGridView8.ColumnCount; j++) row[j] = data[j, i];
                    dataGridView8.Rows.Add(row);
                    for (j = 1; j < dataGridView8.ColumnCount - 1; j++)
                    {
                        double val = Convert.ToDouble(row[j]);
                        if (val > 0) dataGridView8.Rows[dataGridView8.Rows.Count - 1].Cells[j].Style.ForeColor = Color.FromArgb(150, 70, 70);
                        else dataGridView8.Rows[dataGridView8.Rows.Count - 1].Cells[j].Style.ForeColor = C_DOWN;
                        if (max <= val) { max = val; index[0] = i; index[1] = j; }
                    }
                }
                if (max > 0) dataGridView8.Rows[index[0]].Cells[index[1]].Style.ForeColor = C_UP;
                if (i > 0) dataGridView8.CurrentCell.Selected = false;
                if (dataGridView8.ColumnHeadersDefaultCellStyle.BackColor == C_20) dataGridView8.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(30, 30, 30);
                else dataGridView8.ColumnHeadersDefaultCellStyle.BackColor = C_20;
            }
        }
        private void SetGridData9(string data, int i, int j)
        {
            if (this.dataGridView9.InvokeRequired)
            {
                CellGridDataCallback d = new CellGridDataCallback(SetGridData9);
                this.Invoke(d, new object[] { data, i, j });
            }
            else
            {
                dataGridView9.Rows[i].Cells[j].Value = data;
            }
        }

        // UPBIT
        private void button5_Click(object sender, EventArgs e)
        {
            string[,] res = UPBIT_REQUEST_BANK();
            textBox21.Text = "";
            for (int i = 0; i < res.GetLength(1); i++) textBox21.AppendText(res[0, i] + " " + res[1, i] + "\r\n");
        }
        private void button3_Click(object sender, EventArgs e)
        {
            for (int i = 0; i < dataGridView6.RowCount; i++)
            {
                string[] res = UPBIT_REQUEST_주문대기확인(dataGridView6.Rows[i].Cells[0].Value.ToString());
                if (res[0] != "no") { UPBIT_REQUEST_취소(res[0]); SetText21(res[0] + "\r\n"); }
                DELAY(100);
            }
        }
        private void button6_Click(object sender, EventArgs e)
        {
            for (int x = 0; x < dataGridView9.RowCount; x++)
            {
                string[,] res = UPBIT_REQUEST_출금조회(dataGridView9.Rows[x].Cells[0].Value.ToString());
                for (int i = 0; i < res.GetLength(1); i++)
                {
                    for (int j = 0; j < res.GetLength(0); j++) SetText21(res[j, i] + "\r\n");
                    SetText21("\r\n");
                }
                DELAY(100);
            }
        }
        private void button7_Click(object sender, EventArgs e)
        {
            for (int i = 0; i < dataGridView9.RowCount; i++)
            {
                string[,] res = UPBIT_REQUEST_입금대기확인(dataGridView9.Rows[i].Cells[0].Value.ToString());
                for (int j = 0; j < res.GetLength(1); j++) SetText21(res[1, j] + " " + res[3, j] + "\r\n");
                DELAY(100);
            }
        }

        // BINANCE
        private void button16_Click(object sender, EventArgs e)
        {
            int i;
            string[,] data = BINANCE_REQUEST_BANK();
            textBox29.Text = "";
            for (i = 0; i < data.GetLength(1); i++) textBox29.AppendText(data[0, i] + " " + data[1, i] + "\r\n");
        }
        private void button20_Click(object sender, EventArgs e)
        {
            BINANCE_REQUEST_주문(textBox19.Text, true, Convert.ToDecimal(textBox20.Text), Convert.ToDecimal(textBox23.Text));
        }
        private void button9_Click(object sender, EventArgs e)
        {
            string[] binance_trade_chk = BINANCE_REQUEST_주문(textBox19.Text, false, Convert.ToDecimal(textBox20.Text), Convert.ToDecimal(textBox23.Text));
            for (int i = 0; i < binance_trade_chk.Length; i++) SetText1(binance_trade_chk[i] + "\r\n");
        }
        private void button21_Click(object sender, EventArgs e)
        {
            BINANCE_REQUEST_취소(textBox19.Text, Convert.ToInt64(textBox22.Text));
        }
        private void button22_Click(object sender, EventArgs e)
        {
            BINANCE_REQUEST_주문확인(textBox19.Text, Convert.ToInt64(textBox22.Text));
        }
        private void button8_Click(object sender, EventArgs e)
        {
            BINANCE_REQUEST_전체주문취소();
        }
        private void button10_Click(object sender, EventArgs e)
        {
            BINANCE_REQUEST_전체출금조회();
        }
        private void button11_Click(object sender, EventArgs e)
        {
            BINANCE_REQUEST_전체입금조회();
        }

        // STEP
        private void button15_Click(object sender, EventArgs e)
        {
            dataGridView3.Rows.Clear();
            dataGridView4.Rows.Clear();
            string[] data = new string[12];
            data[0] = "비트";
            data[1] = "ETHBTC";
            data[2] = "BTC-ETH";
            data[3] = "50";
            data[4] = "BTC";
            data[5] = "0";
            data[6] = "50";
            data[7] = "USDT";
            AddGridData4(data, 0);
        }
        private void button12_Click(object sender, EventArgs e)
        {
            string[] data = GRID_DATA(dataGridView4, 0);
            BINANCE_비트(0, data, 0);
        }
        private void button13_Click(object sender, EventArgs e)
        {
            string[] data = GRID_DATA(dataGridView4, 0);
            BINANCE_구매(0, data, 0);
        }
        private void button14_Click(object sender, EventArgs e)
        {
            string[] data = GRID_DATA(dataGridView4, 0);
            BINANCE_전송(0, data);
        }

        // TEST
        private void button23_Click(object sender, EventArgs e)
        {
            
        }

    }
}
                                                                                                                                        