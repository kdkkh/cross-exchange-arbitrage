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
using Binance.Net;

/*
 * 바이낸스 : REQUEST_WEIGHT=분당1,200회(초당20), ORDERS=초당10회, ORDERS=하루100,000회
*/

namespace 바이낸스_업비트_빗썸
{
    public partial class Form1 : Form
    {
        bool SIM = true;

        static int NUM = 1000;
        static int TIMENUM = 60;
        static int HOGA_NUM = 10;
        static int SORT_LIST_NUM = 5;
        static double MONEY_KRW = 10; // 만원
        static double UPBIT_KRW_FEE = 0.0005;
        static double UPBIT_TRADE_FEE = 0.0025;
        static double BINANCE_TRADE_FEE = 0.001;
        static double BITHUMB_TRADE_FEE = 0.0015;
        static Color C_UP = Color.FromArgb(255, 128, 128);
        static Color C_DOWN = Color.FromArgb(128, 128, 255);
        static Color C_CEN = Color.FromArgb(180, 180, 180);
        static Color C_BITHUMB = Color.FromArgb(180, 80, 80);
        static Color C_BINANCE = Color.FromArgb(80, 180, 80);
        static Color C_UPBIT = Color.FromArgb(80, 80, 180);
        static TimeSpan WAIT_TRANS = new TimeSpan(0, 10, 0);

        IWebDriver DRIVER;
        WebSocket UPBIT_CLIENT;
        Thread INIT_TD;
        Thread BITHUMB_TD;
        Thread BINANCE_TD;
        Thread SORT_TD;
        Thread SELECT_TD;
        Thread BB_TRADE_TD;
        Thread UB_TRADE_TD;

        bool SERVER = false;                                        // 작동플레그
        int BB_COUNT = 0;                                           // 빗썸-바이낸스코인갯수
        int UB_COUNT = 0;                                           // 업비트-바이낸스코인갯수
        int SORT_PROCESS_COUNT = 0;
        string[,,] SORT_COIN_SET = new string[4, 2, SORT_LIST_NUM]; // MIN-MIN-MAX-MAX, BB-UB, SORTCOIN
        string[,] BITHUMB_WD_ADDR = new string[2, NUM];             // 빗썸입금주소
        string[,] BINANCE_BB_WD_ADDR = new string[2, NUM];          // BB바이낸스입금주소
        string[,] BINANCE_UB_WD_ADDR = new string[2, NUM];          // UB바이낸스입금주소
        string[,] UPBIT_WD_ADDR = new string[2, NUM];               // 업비트입금주소
        double[] UPBIT_TRANS_FEE = new double[NUM];                 // 업비트전송수수료
        double[] BITHUMB_TRANS_FEE = new double[NUM];               // 빗썸전송수수료
        double[] BINANCE_BB_TRANS_FEE = new double[NUM];            // 바이낸스-빗썸전송수수료
        double[] BINANCE_UB_TRANS_FEE = new double[NUM];            // 바이낸스-업비트전송수수료
        double[,,] CHART_BB = new double[2, NUM, TIMENUM];          // BITHUMB-BINANCE, COIN, TIME
        double[,,] CHART_UB = new double[2, NUM, TIMENUM];          // UPBIT-BINANCE, COIN, TIME
        double[,,,] CHART_BB_PRICE = new double[2, 2, NUM, TIMENUM];// BITHUMB-BINANCE, ASK-BID, COIN, TIME
        double[,,,] CHART_UB_PRICE = new double[2, 2, NUM, TIMENUM];// UPBIT-BINANCE, ASK-BID, COIN, TIME

        double[,,] UPBIT_HOGA_SET = new double[4, NUM, HOGA_NUM];   // AP-BP-AC-BC, COIN, HOGA
        double[,,] BITHUMB_HOGA_SET = new double[4, NUM, HOGA_NUM]; // AP-BP-AC-BC, COIN, HOGA
        double[,,] BINANCE_BB_HOGA_SET = new double[4, SORT_LIST_NUM, HOGA_NUM];// AP-BP-AC-BC, COIN, HOGA
        double[,,] BINANCE_UB_HOGA_SET = new double[4, SORT_LIST_NUM, HOGA_NUM];// AP-BP-AC-BC, COIN, HOGA
        double[,] BINANCE_BTCUSDT_HOGA = new double[4, HOGA_NUM];   // BINANCE BTCUSDT HOGA

        // FORM
        public Form1()
        {
            InitializeComponent();
        }
        private void Form1_Load(object sender, EventArgs e)
        {
            if (SIM) button3.BackColor = Color.Green; else button3.BackColor = Color.Black;
            INIT_TD = new Thread(INIT); INIT_TD.Start(); // 초기화
            UPBIT_WEB_DATA_DISPLAY();
            GRIDINIT3();
            GRIDINIT4();
            GRIDINIT5();
            GRIDINIT6();
            GRIDINIT7();
            GRIDINIT8();
        }
        private void Form1_FormClosing(object sender, FormClosingEventArgs e)
        {
            if (SERVER)
            {
                try { UPBIT_CLIENT.Close(); } catch { }
                try { INIT_TD.Abort(); } catch { }
                try { BITHUMB_TD.Abort(); } catch { }
                try { BINANCE_TD.Abort(); } catch { }
                try { SORT_TD.Abort(); } catch { }
                try { SELECT_TD.Abort(); } catch { }
                try { BB_TRADE_TD.Abort(); } catch { }
                try { UB_TRADE_TD.Abort(); } catch { }
                //try { TIMERTHREAD.Change(Timeout.Infinite, Timeout.Infinite); } catch { }
                //try { SORTTHREAD.Change(Timeout.Infinite, Timeout.Infinite); } catch { }
                //try { BUYSELLTHREAD.Change(Timeout.Infinite, Timeout.Infinite); } catch { }
                DELAY(500);
            }
        }

        // INIT
        private void INIT()
        {
            if (!SIM)
            {
                SetText1("[System initialize] START\r\n");
                string[] bithumb_buff = BITHUMB_COIN_LISTUP();      // COIN
                string[,] binance_buff = BINANCE_COIN_LISTUP();     // 0:COINUSDT, 1:COINBTC
                string[,] upbit_buff = UPBIT_COIN_LISTUP();         // 0:KRW-COIN, 1:USDT-COIN, 2:BTC-COIN
                string[,] bb_buff = BB_LISTUP(bithumb_buff, binance_buff);
                string[,] ub = UB_LISTUP(upbit_buff, binance_buff); // UPBIT & BINANCE
                CHROMEOPEN(300, 100, 1400, 850);
                string[,] bb = BITHUMB_FEE_CHK(bb_buff);        // BITHUMB & BINANCE, BITHUMB TRANS FEE
                BINANCE_FEE_CHK(bb, ub);                        // BINANCE TRANS FEE
                UPBIT_FEE_CHK(ub);                              // UPBIT TRANS FEE
                DRIVER.Close();
                BB_COUNT = bb.GetLength(1);
                UB_COUNT = ub.GetLength(1);
                GRIDINIT1(bb);
                GRIDINIT2(ub);
                SetText1("[REAL] ");
            }
            else
            {
                BITHUMB_SIM_CHK();
                
                SetText1("[SIM] ");
            }
            SetText1("[System initialize] END\r\n");
        }
        private void UPBIT_WEB_DATA_DISPLAY()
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
                    i = UPBIT_INDEX(market);
                    for (j = 0; j < HOGA_NUM; j++)
                    {
                        data = TEXT_CUT(data, "ap\":");
                        UPBIT_HOGA_SET[0, i, j] = Convert.ToDouble(data.Substring(0, data.IndexOf(",")));
                        data = TEXT_CUT(data, "bp\":");
                        UPBIT_HOGA_SET[1, i, j] = Convert.ToDouble(data.Substring(0, data.IndexOf(",")));
                        data = TEXT_CUT(data, "as\":");
                        UPBIT_HOGA_SET[2, i, j] = Convert.ToDouble(data.Substring(0, data.IndexOf(",")));
                        data = TEXT_CUT(data, "bs\":");
                        UPBIT_HOGA_SET[3, i, j] = Convert.ToDouble(data.Substring(0, data.IndexOf("}")));
                    }

                    if (Convert.ToDouble(dataGridView2.Rows[i].Cells[1].Value) < UPBIT_HOGA_SET[0, i, 0]) dataGridView2.Rows[i].Cells[1].Style.ForeColor = C_UP;
                    else if (Convert.ToDouble(dataGridView2.Rows[i].Cells[1].Value) > UPBIT_HOGA_SET[0, i, 0]) dataGridView2.Rows[i].Cells[1].Style.ForeColor = C_DOWN;
                    else dataGridView2.Rows[i].Cells[1].Style.ForeColor = C_CEN;
                    if (Convert.ToDouble(dataGridView2.Rows[i].Cells[2].Value) < UPBIT_HOGA_SET[1, i, 0]) dataGridView2.Rows[i].Cells[2].Style.ForeColor = C_UP;
                    else if (Convert.ToDouble(dataGridView2.Rows[i].Cells[2].Value) > UPBIT_HOGA_SET[1, i, 0]) dataGridView2.Rows[i].Cells[2].Style.ForeColor = C_DOWN;
                    else dataGridView2.Rows[i].Cells[2].Style.ForeColor = C_CEN;
                    dataGridView2.Rows[i].Cells[1].Value = UPBIT_HOGA_SET[0, i, 0].ToString();
                    dataGridView2.Rows[i].Cells[2].Value = UPBIT_HOGA_SET[1, i, 0].ToString();
                }
            };
        }
        private string[] BITHUMB_COIN_LISTUP()
        {
            int i = 0;
            int count = 0;
            string[] coin = new String[NUM];
            JObject JObj = BITHUMB_API_REQ("/public/orderbook", "/all");
            if (String.Compare(JObj["status"].ToString(), "0000", true) == 0)
            {
                IList<JToken> results = JObj["data"].Children().ToList();
                foreach (JToken result in results)
                {
                    if (!result.ToString().Contains("timestamp") && !result.ToString().Contains("payment_currency"))
                    {
                        String buff = TEXT_CUT(result.ToString(), "\"");
                        coin[count] = buff.Substring(0, buff.IndexOf("\""));
                        count++;
                    }
                }
            }
            string[] res = new string[count];
            for (i = 0; i < count; i++) res[i] = coin[i];
            SetText1("bithumb_krw : " + count.ToString() + "\r\n");
            return res;
        }
        private string[,] BINANCE_COIN_LISTUP()
        {
            int i = 0;
            int usdt_count = 0;
            int btc_count = 0;
            string[] usdt = new string[NUM];
            string[] btc = new string[NUM];
            using (var client = new BinanceClient())
            {
                var exchangeInfo = client.GetExchangeInfo();
                if (exchangeInfo.Success)
                {
                    for (i = 0; i < exchangeInfo.Data.Symbols.Length; i++)
                    {
                        string buff = exchangeInfo.Data.Symbols[i].Name.ToString();
                        string coin_buff = buff.Substring(0, buff.Length - 4);
                        string btc_buff = buff.Substring(0, buff.Length - 3);

                        if (buff.Replace(coin_buff, "") == "USDT") usdt[usdt_count++] = coin_buff + "USDT";
                        else if (buff.Replace(btc_buff, "") == "BTC") btc[btc_count++] = btc_buff + "BTC";
                    }
                }
            }
            string[,] res = new string[2, btc_count];
            for (i = 0; i < btc_count; i++)
            {
                if (i < usdt_count) res[0, i] = usdt[i]; else res[0, i] = "";
                res[1, i] = btc[i];
            }
            SetText1("binance_usdt : " + usdt_count.ToString() + "\r\n");
            SetText1("binance_btc : " + btc_count.ToString() + "\r\n");
            return res;
        }
        private string[,] UPBIT_COIN_LISTUP()
        {
            int i = 0;
            int krw_count = 0;
            int btc_count = 0;
            int usdt_count = 0;
            string[] krw = new string[NUM];
            string[] btc = new string[NUM];
            string[] usdt = new string[NUM];
            string html = UPBIT_API_REQ("https://api.upbit.com/v1/market/all");
            while (html.Contains("market"))
            {
                html = TEXT_CUT(html, "market\":\"");
                String market_buff = html.Substring(0, html.IndexOf("\""));
                String base_buff = market_buff.Substring(0, market_buff.IndexOf("-"));
                String coin_buff = market_buff.Replace(base_buff + "-", "");
                if (base_buff == "KRW") krw[krw_count++] = market_buff;
                else if (base_buff == "USDT") usdt[usdt_count++] = market_buff;
                else if (base_buff == "BTC") btc[btc_count++] = market_buff;
            }
            string[,] res = new string[3, btc_count];
            for (i = 0; i < btc_count; i++)
            {
                if (i < krw_count) res[0, i] = krw[i]; else res[0, i] = "";
                if (i < usdt_count) res[1, i] = usdt[i]; else res[1, i] = "";
                res[2, i] = btc[i];
            }
            SetText1("upbit_krw : " + krw_count.ToString() + "\r\n");
            SetText1("upbit_usdt : " + usdt_count.ToString() + "\r\n");
            SetText1("upbit_btc : " + btc_count.ToString() + "\r\n");
            return res;
        }
        private string[,] BB_LISTUP(string[] bithumb, string[,] binance)
        {
            int i = 0;
            int j = 0;
            int count = 0;
            string[] bithumb_coin = new string[bithumb.Length];
            string[] binance_coin = new string[bithumb.Length];
            for (i = 0; i < bithumb.Length; i++)
            {
                for (j = 0; j < binance.GetLength(1); j++)
                {
                    string binance_buff = BINANCE_CONVERT(binance[0, j].Replace("USDT", ""));
                    if ((bithumb[i].Length > 0) && (binance[0, j].Length > 0) && (bithumb[i] == binance_buff))
                    {
                        bithumb_coin[count] = bithumb[i];
                        binance_coin[count] = binance[0, j];
                        bithumb[i] = "";
                        count++;
                    }
                }
            }
            for (i = 0; i < bithumb.Length; i++)
            {
                for (j = 0; j < binance.GetLength(1); j++)
                {
                    string binance_buff = BINANCE_CONVERT(binance[1, j].Replace("BTC", ""));
                    if ((bithumb[i].Length > 0) && (binance[1, j].Length > 0) && (bithumb[i] == binance_buff))
                    {
                        bithumb_coin[count] = bithumb[i];
                        binance_coin[count] = binance[1, j];
                        bithumb[i] = "";
                        count++;
                    }
                }
            }
            string[,] res = new string[2, count];
            for (i = 0; i < count; i++)
            {
                res[0, i] = bithumb_coin[i];
                res[1, i] = binance_coin[i];
            }
            SetText1("bb : " + count.ToString() + "\r\n");
            return res;
        }
        private string[,] UB_LISTUP(string[,] upbit, string[,] binance)
        {
            int i = 0;
            int j = 0;
            int count = 0;
            string[] upbit_coin = new string[binance.GetLength(0) * binance.GetLength(1)];
            string[] binance_coin = new string[binance.GetLength(0) * binance.GetLength(1)];

            // 업비트 KRW 있으면 업비트 BTC 제거
            for (i = 0; i < upbit.GetLength(1); i++)
            {
                for (j = 0; j < upbit.GetLength(1); j++)
                {
                    if ((upbit[0, i].Length > 0) && (upbit[2, j].Length > 0))
                    {
                        string upbit_buff = upbit[0, i].Replace("KRW-", "");
                        string other_buff = upbit[2, j].Replace("BTC-", "");
                        if (upbit_buff == other_buff)
                        {
                            upbit[2, j] = "";
                        }
                    }
                }
            }

            // 바이낸스 USDT 있으면 BTC 제거
            for (i = 0; i < binance.GetLength(1); i++)
            {
                for (j = 0; j < binance.GetLength(1); j++)
                {
                    if ((binance[0, i].Length > 0) && (binance[1, j].Length > 0))
                    {
                        string binance_buff = binance[0, i].Replace("USDT", "");
                        string other_buff = binance[1, j].Replace("BTC", "");
                        if (binance_buff == other_buff)
                        {
                            binance[1, j] = "";
                        }
                    }
                }
            }

            // 업비트 KRW & 바이낸스 USDT
            for (i = 0; i < upbit.GetLength(1); i++)
            {
                for (j = 0; j < binance.GetLength(1); j++)
                {
                    if ((upbit[0, i].Length > 0) && (binance[0, j].Length > 0))
                    {
                        string upbit_buff = upbit[0, i].Replace("KRW-", "");
                        string binance_buff = BINANCE_CONVERT(binance[0, j].Replace("USDT", ""));
                        if (upbit_buff == binance_buff)
                        {
                            upbit_coin[count] = upbit[0, i];
                            binance_coin[count] = binance[0, j];
                            upbit[0, i] = "";
                            binance[0, j] = "";
                            count++;
                        }
                    }
                }
            }

            // 업비트 KRW & 바이낸스 BTC
            for (i = 0; i < upbit.GetLength(1); i++)
            {
                for (j = 0; j < binance.GetLength(1); j++)
                {
                    if ((upbit[0, i].Length > 0) && (binance[1, j].Length > 0))
                    {
                        string upbit_buff = upbit[0, i].Replace("KRW-", "");
                        string binance_buff = BINANCE_CONVERT(binance[1, j].Replace("BTC", ""));
                        if (upbit_buff == binance_buff)
                        {
                            upbit_coin[count] = upbit[0, i];
                            binance_coin[count] = binance[1, j];
                            upbit[0, i] = "";
                            binance[1, j] = "";
                            count++;
                        }
                    }
                }
            }

            // 업비트 BTC & 바이낸스 USDT
            for (i = 0; i < upbit.GetLength(1); i++)
            {
                for (j = 0; j < binance.GetLength(1); j++)
                {
                    if ((upbit[2, i].Length > 0) && (binance[0, j].Length > 0))
                    {
                        string upbit_buff = upbit[2, i].Replace("BTC-", "");
                        string binance_buff = BINANCE_CONVERT(binance[0, j].Replace("USDT", ""));
                        if (upbit_buff == binance_buff)
                        {
                            upbit_coin[count] = upbit[2, i];
                            binance_coin[count] = binance[0, j];
                            upbit[2, i] = "";
                            binance[0, j] = "";
                            count++;
                        }
                    }
                }
            }

            // 업비트 BTC & 바이낸스 BTC
            for (i = 0; i < upbit.GetLength(1); i++)
            {
                for (j = 0; j < binance.GetLength(1); j++)
                {
                    if ((upbit[2, i].Length > 0) && (binance[1, j].Length > 0))
                    {
                        string upbit_buff = upbit[2, i].Replace("BTC-", "");
                        string binance_buff = BINANCE_CONVERT(binance[1, j].Replace("BTC", ""));
                        if (upbit_buff == binance_buff)
                        {
                            upbit_coin[count] = upbit[2, i];
                            binance_coin[count] = binance[1, j];
                            upbit[2, i] = "";
                            binance[1, j] = "";
                            count++;
                        }
                    }
                }
            }

            string[,] res = new string[2, count];
            for (i = 0; i < count; i++)
            {
                res[0, i] = upbit_coin[i];
                res[1, i] = binance_coin[i];
                //SetText1(res[0, i] + "  	" + res[1, i] + "\r\n");
            }

            SetText1("ub : " + count.ToString() + "\r\n");
            return res;
        }
        private string[,] UB_OVERLAP(string[] a, string[] b)
        {
            int i = 0;
            int j = 0;
            int count = 0;
            int max = (a.Length > b.Length) ? a.Length : b.Length;
            int min = (a.Length > b.Length) ? b.Length : a.Length;
            string[,] res_buff = new string[2, max];
            for (i = 0; i < a.Length; i++)
            {
                string aa = a[i].Substring(0, a[i].IndexOf("	"));
                if (aa.Contains("KRW")) aa = aa.Replace("KRW-", "");
                else if (aa.Contains("BTC")) aa = aa.Replace("BTC-", "");
                for (j = 0; j < b.Length; j++)
                {
                    string bb = b[j].Substring(0, b[j].IndexOf("	"));
                    if (bb.Contains("USDT")) bb = bb.Replace("USDT", "");
                    else if (bb.Contains("BTC")) bb = bb.Replace("BTC", "");
                    if (aa == bb)
                    {
                        res_buff[0, count] = a[i];
                        res_buff[1, count] = b[j];
                        count++;
                        break;
                    }
                }
            }

            string[,] res = new string[2, count];
            for (i = 0; i < count; i++)
            {
                res[0, i] = res_buff[0, i];
                res[1, i] = res_buff[1, i];
            }

            return res;
        }
        private void BITHUMB_SIM_CHK()
        {
            int i = 0;
            string[] data0 = FILEREAD("BITHUMB_BB.txt");
            string[] data1 = FILEREAD("BINANCE_BB.txt");
            string[] data2 = FILEREAD("UPBIT_UB.txt");
            string[] data3 = FILEREAD("BINANCE_UB.txt");

            BB_COUNT = data0.Length;
            string[,] bb = new string[2, BB_COUNT];
            for (i = 0; i < BB_COUNT; i++)
            {
                bb[0, i] = data0[i].Substring(0, data0[i].IndexOf("	"));
                data0[i] = TEXT_CUT(data0[i], "	");
                BITHUMB_TRANS_FEE[i] = Convert.ToDouble(data0[i].Substring(0, data0[i].IndexOf("	")));
                data0[i] = TEXT_CUT(data0[i], "	");
                if (data0[i].Contains("	"))
                {
                    BITHUMB_WD_ADDR[0, i] = data0[i].Substring(0, data0[i].IndexOf("	"));
                    data0[i] = TEXT_CUT(data0[i], "	");
                    BITHUMB_WD_ADDR[1, i] = data0[i];
                }
                else
                {
                    BITHUMB_WD_ADDR[0, i] = data0[i];
                    BITHUMB_WD_ADDR[1, i] = "";
                }

                bb[1, i] = data1[i].Substring(0, data1[i].IndexOf("	"));
                data1[i] = TEXT_CUT(data1[i], "	");
                BINANCE_BB_TRANS_FEE[i] = Convert.ToDouble(data1[i].Substring(0, data1[i].IndexOf("	")));
                data1[i] = TEXT_CUT(data1[i], "	");
                if (data1[i].Contains("	"))
                {
                    BINANCE_BB_WD_ADDR[0, i] = data1[i].Substring(0, data1[i].IndexOf("	"));
                    data1[i] = TEXT_CUT(data1[i], "	");
                    BINANCE_BB_WD_ADDR[1, i] = data1[i];
                }
                else
                {
                    BINANCE_BB_WD_ADDR[0, i] = data1[i];
                    BINANCE_BB_WD_ADDR[1, i] = "";
                }
            }

            string[,] ub_buff = UB_OVERLAP(data2, data3);

            UB_COUNT = ub_buff.GetLength(1);
            string[,] ub = new string[2, UB_COUNT];
            for (i = 0; i < UB_COUNT; i++)
            {
                ub[0, i] = ub_buff[0, i].Substring(0, ub_buff[0, i].IndexOf("	"));
                ub_buff[0, i] = TEXT_CUT(ub_buff[0, i], "	");
                UPBIT_TRANS_FEE[i] = Convert.ToDouble(ub_buff[0, i].Substring(0, ub_buff[0, i].IndexOf("	")));
                ub_buff[0, i] = TEXT_CUT(ub_buff[0, i], "	");
                if (ub_buff[0, i].Contains("	"))
                {
                    UPBIT_WD_ADDR[0, i] = ub_buff[0, i].Substring(0, ub_buff[0, i].IndexOf("	"));
                    ub_buff[0, i] = TEXT_CUT(ub_buff[0, i], "	");
                    UPBIT_WD_ADDR[1, i] = ub_buff[0, i];
                }
                else
                {
                    UPBIT_WD_ADDR[0, i] = ub_buff[0, i];
                    UPBIT_WD_ADDR[1, i] = "";
                }

                ub[1, i] = ub_buff[1, i].Substring(0, ub_buff[1, i].IndexOf("	"));
                ub_buff[1, i] = TEXT_CUT(ub_buff[1, i], "	");
                BINANCE_UB_TRANS_FEE[i] = Convert.ToDouble(ub_buff[1, i].Substring(0, ub_buff[1, i].IndexOf("	")));
                ub_buff[1, i] = TEXT_CUT(ub_buff[1, i], "	");
                if (ub_buff[1, i].Contains("	"))
                {
                    BINANCE_UB_WD_ADDR[0, i] = ub_buff[1, i].Substring(0, ub_buff[1, i].IndexOf("	"));
                    ub_buff[1, i] = TEXT_CUT(ub_buff[1, i], "	");
                    BINANCE_UB_WD_ADDR[1, i] = ub_buff[1, i];
                }
                else
                {
                    BINANCE_UB_WD_ADDR[0, i] = ub_buff[1, i];
                    BINANCE_UB_WD_ADDR[1, i] = "";
                }
            }
            SetText1("BB : " + BB_COUNT + ", UB : " + UB_COUNT + "\r\n");
            SetText1("file read done\r\n");

            GRIDINIT1(bb);
            GRIDINIT2(ub);
        }
        private string[,] BITHUMB_FEE_CHK(string[,] coin)
        {
            int i = 0;
            int count = 0;
            SetText1("bithumb crawling...");
            string[] bithumb = new string[coin.GetLength(1)];
            string[] binance = new string[coin.GetLength(1)];
            DRIVER.Navigate().GoToUrl("https://www.bithumb.com/u1/US138");
            DELAY(100);
            IWebElement table = DRIVER.FindElement(By.ClassName("content_feeinfo")).FindElements(By.TagName("table"))[1];
            foreach (var elem in table.FindElement(By.TagName("tbody")).FindElements(By.TagName("tr")))
            {
                String money_type = elem.FindElement(By.ClassName("money_type")).Text;
                money_type = TEXT_CUT(money_type, "(");
                money_type = money_type.Replace(")", "");
                List<IWebElement> divs = elem.FindElements(By.TagName("div")).ToList();
                if (divs[divs.Count - 1].Text != "-") // 입출금가능
                {
                    for (i = 0; i < coin.GetLength(1); i++)
                    {
                        if (coin[0, i] == money_type)
                        {
                            bithumb[count] = coin[0, i];
                            binance[count] = coin[1, i];
                            BITHUMB_TRANS_FEE[count] = Convert.ToDouble(divs[divs.Count - 2].Text);
                            count++;
                            break;
                        }
                    }
                }
            }

            string[,] res = new string[2, count];
            for (i = 0; i < count; i++)
            {
                res[0, i] = bithumb[i];
                res[1, i] = binance[i];
            }
            SetText1("done\r\n");
            return res;
        }
        private void BINANCE_FEE_CHK(string[,] bb, string[,] ub)
        {
            int i = 0;
            SetText1("binance crawling...");
            DRIVER.Navigate().GoToUrl("https://www.binance.com/kr/fee/schedule");
            DELAY(100);
            IWebElement table = DRIVER.FindElements(By.ClassName("ant-table-tbody"))[1];
            foreach (var elem in table.FindElements(By.TagName("tr")))
            {
                String coin = elem.FindElements(By.TagName("td"))[0].Text;
                String fee = elem.FindElements(By.TagName("td"))[3].Text;
                for (i = 0; i < bb.GetLength(1); i++)
                {
                    if (coin == BINANCE_CONVERT(bb[0, i]))
                    {
                        BINANCE_BB_TRANS_FEE[i] = Convert.ToDouble(fee.Substring(0, fee.IndexOf(" ")));
                        break;
                    }
                }
                for (i = 0; i < ub.GetLength(1); i++)
                {
                    if (coin == BINANCE_CONVERT(ub[0, i].Substring(ub[0, i].IndexOf("-") + 1, ub[0, i].Length - (ub[0, i].IndexOf("-") + 1))))
                    {
                        BINANCE_UB_TRANS_FEE[i] = Convert.ToDouble(fee.Substring(0, fee.IndexOf(" ")));
                        break;
                    }
                }
            }
            SetText1(" done\r\n");
        }
        private void UPBIT_FEE_CHK(string[,] ub)
        {
            SetText1("upbit crawling...");
            DRIVER.Navigate().GoToUrl("https://www.upbit.com/service_center/guide");
            while (DRIVER.FindElements(By.TagName("div")).Count < 14) DELAY(1000); // 페이지 뜰때까지 기다림
            DRIVER.FindElement(By.XPath("//*[@id=\"root\"]/div/div[2]/div[2]/div/section[2]/article/div/span/ul/li[2]")).Click();
            DELAY(1000);
            IWebElement elem_total = DRIVER.FindElement(By.XPath("//*[@id=\"root\"]/div/div[2]/div[2]/div/section[2]/article/div/div"));
            IList<IWebElement> elems = elem_total.FindElements(By.ClassName("tableB"));

            int i = 0;
            int j = 0;
            int count = 0;
            int fee_count = 0;
            string[] upbit_withdraw = new string[NUM];
            string[] upbit_fee = new string[NUM];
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

            for (i = 0; i < count; i++)
            {
                for (j = 0; j < ub.GetLength(1); j++)
                {
                    string buff = ub[0, j];
                    buff = buff.Substring(buff.IndexOf("-") + 1, buff.Length - (buff.IndexOf("-") + 1));
                    if (buff == upbit_withdraw[i])
                    {
                        UPBIT_TRANS_FEE[j] = Convert.ToDouble(upbit_fee[i]);
                        break;
                    }
                }
            }

            //for (j = 0; j < ub.GetLength(1); j++) SetText1(ub[0, j] + " " + UPBIT_TRANS_FEE[j] + "\r\n");

            SetText1(" done\r\n");
        }
        public delegate void NewGridData1Callback(string[,] data);
        private void GRIDINIT1(string[,] data)
        {
            if (this.dataGridView1.InvokeRequired)
            {
                NewGridData1Callback d = new NewGridData1Callback(GRIDINIT1);
                this.Invoke(d, new object[] { data });
            }
            else
            {
                int i = 0;
                int columns_num = 12;
                DataGridViewTextBoxColumn[] GRID = new DataGridViewTextBoxColumn[columns_num];
                dataGridView1.DefaultCellStyle.BackColor = Color.Black;
                dataGridView1.DefaultCellStyle.ForeColor = C_CEN;
                dataGridView1.AdvancedColumnHeadersBorderStyle.All = DataGridViewAdvancedCellBorderStyle.None;
                dataGridView1.AdvancedCellBorderStyle.All = DataGridViewAdvancedCellBorderStyle.None;
                dataGridView1.ColumnHeadersDefaultCellStyle.BackColor = Color.Black;
                dataGridView1.ColumnHeadersDefaultCellStyle.ForeColor = C_CEN;
                dataGridView1.AllowUserToAddRows = false;
                dataGridView1.Columns.Clear();
                for (i = 0; i < columns_num; i++)
                {
                    GRID[i] = new DataGridViewTextBoxColumn();
                    GRID[i].Name = "text";
                }
                GRID[0].HeaderText = "BITHUMB";
                GRID[1].HeaderText = "ASK";
                GRID[2].HeaderText = "BID";
                GRID[3].HeaderText = "ASK";
                GRID[4].HeaderText = "BID";
                GRID[5].HeaderText = "BINANCE";
                GRID[6].HeaderText = "BIT-BIN";
                GRID[7].HeaderText = "BIN-BIT";
                GRID[8].HeaderText = "BIT-DIV-A";
                GRID[9].HeaderText = "BIT-DIV-B";
                GRID[10].HeaderText = "BIN-DIV-A";
                GRID[11].HeaderText = "BIN-DIV-B";
                for (i = 0; i < columns_num; i++) dataGridView1.Columns.Add(GRID[i]);
                dataGridView1.Columns[0].Width = 100;
                dataGridView1.Columns[1].Width = 80;
                dataGridView1.Columns[2].Width = 80;
                dataGridView1.Columns[3].Width = 80;
                dataGridView1.Columns[4].Width = 80;
                dataGridView1.Columns[5].Width = 100;
                dataGridView1.Columns[6].Width = 80;
                dataGridView1.Columns[7].Width = 80;
                dataGridView1.Columns[8].Width = 80;
                dataGridView1.Columns[9].Width = 80;
                dataGridView1.Columns[10].Width = 80;
                dataGridView1.Columns[11].Width = 80;
                dataGridView1.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.BottomRight;
                dataGridView1.DefaultCellStyle.Alignment = DataGridViewContentAlignment.BottomRight;
                dataGridView1.Rows.Clear();
                dataGridView1.EnableHeadersVisualStyles = false;
                dataGridView1.RowHeadersVisible = false;

                dataGridView1.Columns[0].HeaderCell.Style.ForeColor = C_BITHUMB;
                dataGridView1.Columns[5].HeaderCell.Style.ForeColor = C_BINANCE;
                dataGridView1.Columns[6].HeaderCell.Style.ForeColor = C_BITHUMB;
                dataGridView1.Columns[7].HeaderCell.Style.ForeColor = C_BINANCE;
                dataGridView1.Columns[8].HeaderCell.Style.ForeColor = C_BITHUMB;
                dataGridView1.Columns[9].HeaderCell.Style.ForeColor = C_BITHUMB;
                dataGridView1.Columns[10].HeaderCell.Style.ForeColor = C_BINANCE;
                dataGridView1.Columns[11].HeaderCell.Style.ForeColor = C_BINANCE;
                for (i = 0; i < data.GetLength(1); i++)
                {
                    dataGridView1.Rows.Add(data[0, i], "0", "0", "0", "0", data[1, i], "0", "0");
                }
                if (data.GetLength(1) > 0) dataGridView1.CurrentCell.Selected = false;
            }
        }
        private void GRIDINIT2(string[,] data)
        {
            if (this.dataGridView2.InvokeRequired)
            {
                NewGridData1Callback d = new NewGridData1Callback(GRIDINIT2);
                this.Invoke(d, new object[] { data });
            }
            else
            {
                int i = 0;
                int columns_num = 12;
                DataGridViewTextBoxColumn[] GRID = new DataGridViewTextBoxColumn[columns_num];
                dataGridView2.DefaultCellStyle.BackColor = Color.Black;
                dataGridView2.DefaultCellStyle.ForeColor = C_CEN;
                dataGridView2.AdvancedColumnHeadersBorderStyle.All = DataGridViewAdvancedCellBorderStyle.None;
                dataGridView2.AdvancedCellBorderStyle.All = DataGridViewAdvancedCellBorderStyle.None;
                dataGridView2.ColumnHeadersDefaultCellStyle.BackColor = Color.Black;
                dataGridView2.ColumnHeadersDefaultCellStyle.ForeColor = C_CEN;
                dataGridView2.AllowUserToAddRows = false;
                dataGridView2.Columns.Clear();
                for (i = 0; i < columns_num; i++)
                {
                    GRID[i] = new DataGridViewTextBoxColumn();
                    GRID[i].Name = "text";
                }
                GRID[0].HeaderText = "UPBIT";
                GRID[1].HeaderText = "ASK";
                GRID[2].HeaderText = "BID";
                GRID[3].HeaderText = "ASK";
                GRID[4].HeaderText = "BID";
                GRID[5].HeaderText = "BINANCE";
                GRID[6].HeaderText = "UP-BIN";
                GRID[7].HeaderText = "BIN-UP";
                GRID[8].HeaderText = "UP-DIV-A";
                GRID[9].HeaderText = "UP-DIV-B";
                GRID[10].HeaderText = "UP-DIV-A";
                GRID[11].HeaderText = "UP-DIV-B";
                for (i = 0; i < columns_num; i++) dataGridView2.Columns.Add(GRID[i]);
                dataGridView2.Columns[0].Width = 100;
                dataGridView2.Columns[1].Width = 80;
                dataGridView2.Columns[2].Width = 80;
                dataGridView2.Columns[3].Width = 80;
                dataGridView2.Columns[4].Width = 80;
                dataGridView2.Columns[5].Width = 100;
                dataGridView2.Columns[6].Width = 80;
                dataGridView2.Columns[7].Width = 80;
                dataGridView2.Columns[8].Width = 80;
                dataGridView2.Columns[9].Width = 80;
                dataGridView2.Columns[10].Width = 80;
                dataGridView2.Columns[11].Width = 80;
                dataGridView2.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.BottomRight;
                dataGridView2.DefaultCellStyle.Alignment = DataGridViewContentAlignment.BottomRight;
                dataGridView2.Rows.Clear();
                dataGridView2.EnableHeadersVisualStyles = false;
                dataGridView2.RowHeadersVisible = false;

                dataGridView2.Columns[0].HeaderCell.Style.ForeColor = C_UPBIT;
                dataGridView2.Columns[5].HeaderCell.Style.ForeColor = C_BINANCE;
                dataGridView2.Columns[6].HeaderCell.Style.ForeColor = C_UPBIT;
                dataGridView2.Columns[7].HeaderCell.Style.ForeColor = C_BINANCE;
                dataGridView2.Columns[8].HeaderCell.Style.ForeColor = C_UPBIT;
                dataGridView2.Columns[9].HeaderCell.Style.ForeColor = C_UPBIT;
                dataGridView2.Columns[10].HeaderCell.Style.ForeColor = C_BINANCE;
                dataGridView2.Columns[11].HeaderCell.Style.ForeColor = C_BINANCE;
                for (i = 0; i < data.GetLength(1); i++)
                {
                    dataGridView2.Rows.Add(data[0, i], "0", "0", "0", "0", data[1, i], "0", "0");
                }
                if (data.GetLength(1) > 0) dataGridView2.CurrentCell.Selected = false;
            }
        }
        private void GRIDINIT3()
        {
            int i = 0;
            int columns_num = 12;
            DataGridViewTextBoxColumn[] GRID = new DataGridViewTextBoxColumn[columns_num];
            dataGridView3.DefaultCellStyle.BackColor = Color.Black;
            dataGridView3.DefaultCellStyle.ForeColor = C_CEN;
            dataGridView3.AdvancedColumnHeadersBorderStyle.All = DataGridViewAdvancedCellBorderStyle.None;
            dataGridView3.AdvancedCellBorderStyle.All = DataGridViewAdvancedCellBorderStyle.None;
            dataGridView3.ColumnHeadersDefaultCellStyle.BackColor = Color.Black;
            dataGridView3.ColumnHeadersDefaultCellStyle.ForeColor = C_CEN;
            dataGridView3.AllowUserToAddRows = false;
            dataGridView3.Columns.Clear();
            for (i = 0; i < columns_num; i++)
            {
                GRID[i] = new DataGridViewTextBoxColumn();
                GRID[i].Name = "text";
            }
            GRID[0].HeaderText = "BITHUMB";
            GRID[columns_num - 1].HeaderText = "BINANCE";
            for (i = 1; i < columns_num - 1; i++) GRID[i].HeaderText = (MONEY_KRW * i).ToString();
            for (i = 0; i < columns_num; i++) dataGridView3.Columns.Add(GRID[i]);
            dataGridView3.Columns[0].Width = 100;
            for (i = 1; i < columns_num - 1; i++) dataGridView3.Columns[i].Width = 80;
            dataGridView3.Columns[columns_num - 1].Width = 100;
            dataGridView3.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.BottomRight;
            dataGridView3.DefaultCellStyle.Alignment = DataGridViewContentAlignment.BottomRight;
            dataGridView3.Rows.Clear();
            dataGridView3.EnableHeadersVisualStyles = false;
            dataGridView3.RowHeadersVisible = false;
            dataGridView3.Columns[0].HeaderCell.Style.ForeColor = C_BITHUMB;
            dataGridView3.Columns[columns_num - 1].HeaderCell.Style.ForeColor = C_BINANCE;
            for (i = 0; i < SORT_LIST_NUM; i++) dataGridView3.Rows.Add();
            dataGridView3.CurrentCell.Selected = false;
        }
        private void GRIDINIT4()
        {
            int i = 0;
            int columns_num = 12;
            DataGridViewTextBoxColumn[] GRID = new DataGridViewTextBoxColumn[columns_num];
            dataGridView4.DefaultCellStyle.BackColor = Color.Black;
            dataGridView4.DefaultCellStyle.ForeColor = C_CEN;
            dataGridView4.AdvancedColumnHeadersBorderStyle.All = DataGridViewAdvancedCellBorderStyle.None;
            dataGridView4.AdvancedCellBorderStyle.All = DataGridViewAdvancedCellBorderStyle.None;
            dataGridView4.ColumnHeadersDefaultCellStyle.BackColor = Color.Black;
            dataGridView4.ColumnHeadersDefaultCellStyle.ForeColor = C_CEN;
            dataGridView4.AllowUserToAddRows = false;
            dataGridView4.Columns.Clear();
            for (i = 0; i < columns_num; i++)
            {
                GRID[i] = new DataGridViewTextBoxColumn();
                GRID[i].Name = "text";
            }
            GRID[0].HeaderText = "BINANCE";
            GRID[columns_num - 1].HeaderText = "BITHUMB";
            for (i = 1; i < columns_num - 1; i++) GRID[i].HeaderText = (MONEY_KRW * 10 * i).ToString();
            for (i = 0; i < columns_num; i++) dataGridView4.Columns.Add(GRID[i]);
            dataGridView4.Columns[0].Width = 100;
            for (i = 1; i < columns_num - 1; i++) dataGridView4.Columns[i].Width = 80;
            dataGridView4.Columns[columns_num - 1].Width = 100;
            dataGridView4.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.BottomRight;
            dataGridView4.DefaultCellStyle.Alignment = DataGridViewContentAlignment.BottomRight;
            dataGridView4.Rows.Clear();
            dataGridView4.EnableHeadersVisualStyles = false;
            dataGridView4.RowHeadersVisible = false;
            dataGridView4.Columns[0].HeaderCell.Style.ForeColor = C_BINANCE;
            dataGridView4.Columns[columns_num - 1].HeaderCell.Style.ForeColor = C_BITHUMB;
            for (i = 0; i < SORT_LIST_NUM; i++) dataGridView4.Rows.Add();
            dataGridView4.CurrentCell.Selected = false;
        }
        private void GRIDINIT5()
        {
            int i = 0;
            int columns_num = 12;
            DataGridViewTextBoxColumn[] GRID = new DataGridViewTextBoxColumn[columns_num];
            dataGridView5.DefaultCellStyle.BackColor = Color.Black;
            dataGridView5.DefaultCellStyle.ForeColor = C_CEN;
            dataGridView5.AdvancedColumnHeadersBorderStyle.All = DataGridViewAdvancedCellBorderStyle.None;
            dataGridView5.AdvancedCellBorderStyle.All = DataGridViewAdvancedCellBorderStyle.None;
            dataGridView5.ColumnHeadersDefaultCellStyle.BackColor = Color.Black;
            dataGridView5.ColumnHeadersDefaultCellStyle.ForeColor = C_CEN;
            dataGridView5.AllowUserToAddRows = false;
            dataGridView5.Columns.Clear();
            for (i = 0; i < columns_num; i++)
            {
                GRID[i] = new DataGridViewTextBoxColumn();
                GRID[i].Name = "text";
            }
            GRID[0].HeaderText = "UPBIT";
            GRID[columns_num - 1].HeaderText = "BINANCE";
            for (i = 1; i < columns_num - 1; i++) GRID[i].HeaderText = (MONEY_KRW * i).ToString();
            for (i = 0; i < columns_num; i++) dataGridView5.Columns.Add(GRID[i]);
            dataGridView5.Columns[0].Width = 100;
            for (i = 1; i < columns_num - 1; i++) dataGridView5.Columns[i].Width = 80;
            dataGridView5.Columns[columns_num - 1].Width = 100;
            dataGridView5.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.BottomRight;
            dataGridView5.DefaultCellStyle.Alignment = DataGridViewContentAlignment.BottomRight;
            dataGridView5.Rows.Clear();
            dataGridView5.EnableHeadersVisualStyles = false;
            dataGridView5.RowHeadersVisible = false;
            dataGridView5.Columns[0].HeaderCell.Style.ForeColor = C_UPBIT;
            dataGridView5.Columns[columns_num - 1].HeaderCell.Style.ForeColor = C_BINANCE;
            for (i = 0; i < SORT_LIST_NUM; i++) dataGridView5.Rows.Add();
            dataGridView5.CurrentCell.Selected = false;
        }
        private void GRIDINIT6()
        {
            int i = 0;
            int columns_num = 12;
            DataGridViewTextBoxColumn[] GRID = new DataGridViewTextBoxColumn[columns_num];
            dataGridView6.DefaultCellStyle.BackColor = Color.Black;
            dataGridView6.DefaultCellStyle.ForeColor = C_CEN;
            dataGridView6.AdvancedColumnHeadersBorderStyle.All = DataGridViewAdvancedCellBorderStyle.None;
            dataGridView6.AdvancedCellBorderStyle.All = DataGridViewAdvancedCellBorderStyle.None;
            dataGridView6.ColumnHeadersDefaultCellStyle.BackColor = Color.Black;
            dataGridView6.ColumnHeadersDefaultCellStyle.ForeColor = C_CEN;
            dataGridView6.AllowUserToAddRows = false;
            dataGridView6.Columns.Clear();
            for (i = 0; i < columns_num; i++)
            {
                GRID[i] = new DataGridViewTextBoxColumn();
                GRID[i].Name = "text";
            }
            GRID[0].HeaderText = "BINANCE";
            GRID[columns_num - 1].HeaderText = "UPBIT";
            for (i = 1; i < columns_num - 1; i++) GRID[i].HeaderText = (MONEY_KRW * 10 * i).ToString();
            for (i = 0; i < columns_num; i++) dataGridView6.Columns.Add(GRID[i]);
            dataGridView6.Columns[0].Width = 100;
            for (i = 1; i < columns_num - 1; i++) dataGridView6.Columns[i].Width = 80;
            dataGridView6.Columns[columns_num - 1].Width = 100;
            dataGridView6.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.BottomRight;
            dataGridView6.DefaultCellStyle.Alignment = DataGridViewContentAlignment.BottomRight;
            dataGridView6.Rows.Clear();
            dataGridView6.EnableHeadersVisualStyles = false;
            dataGridView6.RowHeadersVisible = false;
            dataGridView6.Columns[0].HeaderCell.Style.ForeColor = C_BINANCE;
            dataGridView6.Columns[columns_num - 1].HeaderCell.Style.ForeColor = C_UPBIT;
            for (i = 0; i < SORT_LIST_NUM; i++) dataGridView6.Rows.Add();
            dataGridView6.CurrentCell.Selected = false;
        }
        private void GRIDINIT7()
        {
            int i = 0;
            int columns_num = 14;
            DataGridViewTextBoxColumn[] GRID = new DataGridViewTextBoxColumn[columns_num];
            dataGridView7.DefaultCellStyle.BackColor = Color.Black;
            dataGridView7.DefaultCellStyle.ForeColor = C_CEN;
            dataGridView7.AdvancedColumnHeadersBorderStyle.All = DataGridViewAdvancedCellBorderStyle.None;
            dataGridView7.AdvancedCellBorderStyle.All = DataGridViewAdvancedCellBorderStyle.None;
            dataGridView7.ColumnHeadersDefaultCellStyle.BackColor = Color.Black;
            dataGridView7.ColumnHeadersDefaultCellStyle.ForeColor = C_CEN;
            dataGridView7.AllowUserToAddRows = false;
            dataGridView7.Columns.Clear();
            for (i = 0; i < columns_num; i++)
            {
                GRID[i] = new DataGridViewTextBoxColumn();
                GRID[i].Name = "text";
            }
            GRID[0].HeaderText = "COIN";
            GRID[1].HeaderText = "상태";
            GRID[2].HeaderText = "임계값";
            GRID[3].HeaderText = "구매AD";
            GRID[4].HeaderText = "구매BD";
            GRID[5].HeaderText = "판매AD";
            GRID[6].HeaderText = "판매BD";
            GRID[7].HeaderText = "원금";
            GRID[8].HeaderText = "구매갯수";
            GRID[9].HeaderText = "판매수";
            GRID[10].HeaderText = "회수금";
            GRID[11].HeaderText = "COIN";
            GRID[12].HeaderText = "시간";
            GRID[13].HeaderText = "수익";
            for (i = 0; i < columns_num; i++)
            {
                dataGridView7.Columns.Add(GRID[i]);
                dataGridView7.Columns[i].Width = 70;
            }
            dataGridView7.Columns[0].Width = 80;
            dataGridView7.Columns[8].Width = 80;
            dataGridView7.Columns[11].Width = 80;
            dataGridView7.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.BottomRight;
            dataGridView7.DefaultCellStyle.Alignment = DataGridViewContentAlignment.BottomRight;
            dataGridView7.Rows.Clear();
            dataGridView7.EnableHeadersVisualStyles = false;
            dataGridView7.RowHeadersVisible = false;
        }
        private void GRIDINIT8()
        {
            int i = 0;
            int columns_num = 14;
            DataGridViewTextBoxColumn[] GRID = new DataGridViewTextBoxColumn[columns_num];
            dataGridView8.DefaultCellStyle.BackColor = Color.Black;
            dataGridView8.DefaultCellStyle.ForeColor = C_CEN;
            dataGridView8.AdvancedColumnHeadersBorderStyle.All = DataGridViewAdvancedCellBorderStyle.None;
            dataGridView8.AdvancedCellBorderStyle.All = DataGridViewAdvancedCellBorderStyle.None;
            dataGridView8.ColumnHeadersDefaultCellStyle.BackColor = Color.Black;
            dataGridView8.ColumnHeadersDefaultCellStyle.ForeColor = C_CEN;
            dataGridView8.AllowUserToAddRows = false;
            dataGridView8.Columns.Clear();
            for (i = 0; i < columns_num; i++)
            {
                GRID[i] = new DataGridViewTextBoxColumn();
                GRID[i].Name = "text";
            }
            GRID[0].HeaderText = "COIN";
            GRID[1].HeaderText = "상태";
            GRID[2].HeaderText = "임계값";
            GRID[3].HeaderText = "구매AD";
            GRID[4].HeaderText = "구매BD";
            GRID[5].HeaderText = "판매AD";
            GRID[6].HeaderText = "판매BD";
            GRID[7].HeaderText = "원금";
            GRID[8].HeaderText = "구매갯수";
            GRID[9].HeaderText = "판매수";
            GRID[10].HeaderText = "회수금";
            GRID[11].HeaderText = "COIN";
            GRID[12].HeaderText = "시간";
            GRID[13].HeaderText = "수익";
            for (i = 0; i < columns_num; i++)
            {
                dataGridView8.Columns.Add(GRID[i]);
                dataGridView8.Columns[i].Width = 70;
            }
            dataGridView8.Columns[0].Width = 80;
            dataGridView8.Columns[8].Width = 80;
            dataGridView8.Columns[11].Width = 80;
            dataGridView8.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.BottomRight;
            dataGridView8.DefaultCellStyle.Alignment = DataGridViewContentAlignment.BottomRight;
            dataGridView8.Rows.Clear();
            dataGridView8.EnableHeadersVisualStyles = false;
            dataGridView8.RowHeadersVisible = false;
        }

        // API
        private string UPBIT_API_REQ(String url)
        {
            HttpWebRequest request;
            request = (HttpWebRequest)WebRequest.Create(url);
            //request.Headers.Add("Authorization", authorizationToken);
            request.Method = "GET";
            request.Accept = "application/json";
            request.ContentType = "application/json";
            HttpWebResponse response = (HttpWebResponse)request.GetResponse();

            if (response.StatusCode == HttpStatusCode.OK)
            {
                for (int i = 0; i < response.Headers.Count; i++)
                {
                    string txt = response.Headers[i].ToString();
                    //if (txt.Contains("min") && txt.Contains("sec")) SetLabel1(txt);
                }
                StreamReader stream = new StreamReader(response.GetResponseStream());
                return stream.ReadToEnd();
            }
            else return null;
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
        private JObject BITHUMB_API_REQ(String ep, String pa)
        {
            string api_key = "{BITHUMB_API_KEY}";
            string api_secret = "{BITHUMB_API_SECRET}";
            XCoinAPI hAPI_Svr;
            JObject JObj = null;
            string sRespBodyData = string.Empty;
            hAPI_Svr = new XCoinAPI(api_key, api_secret);
            JObj = hAPI_Svr.xcoinApiCall(ep, pa, ref sRespBodyData);
            if (JObj == null)
            {
                textBox1.AppendText("Error occurred!\r\n");
                textBox1.AppendText("HTTP Response JSON Data: {0}" + sRespBodyData + "\r\n");
            }
            return JObj;
        }
        private void BITHUMB_ORDERBOOK()
        {
            int i = 0;
            int hoga_num = 5;
            //SetText1("Bithumb Process Start\r\n");
            while (SERVER)
            {
                DateTime dt = DateTime.Now;
                bool enable = true;
                String buff = null;
                JObject JObj = BITHUMB_API_REQ("/public/orderbook", "/all");
                if (String.Compare(JObj["status"].ToString(), "0000", true) == 0)
                {
                    IList<JToken> results = JObj["data"].Children().ToList();
                    foreach (JToken result in results)
                    {
                        if (!result.ToString().Contains("timestamp") && !result.ToString().Contains("payment_currency"))
                        {
                            bool chk = false;
                            int index = 0;
                            buff = TEXT_CUT(result.ToString(), "\"");
                            String coin = buff.Substring(0, buff.IndexOf("\""));
                            for (i = 0; i < BB_COUNT; i++) if (dataGridView1.Rows[i].Cells[0].Value.ToString() == coin) { chk = true; index = i; }
                            String buff_buff = null;
                            if (chk)
                            {
                                buff = TEXT_CUT(result.ToString(), "bids");
                                buff_buff = buff.Substring(0, buff.IndexOf("asks"));
                                for (i = 0; i < hoga_num; i++)
                                {
                                    if (!buff_buff.Contains("quantity")) break;
                                    buff_buff = TEXT_CUT(buff_buff, "quantity\":");
                                    buff_buff = TEXT_CUT(buff_buff, "\"");
                                    try { BITHUMB_HOGA_SET[3, index, i] = Convert.ToDouble(buff_buff.Substring(0, buff_buff.IndexOf("\""))); }
                                    catch { BITHUMB_HOGA_SET[3, index, i] = 0; enable = false; }
                                    if (!buff_buff.Contains("price")) { break; }
                                    buff_buff = TEXT_CUT(buff_buff, "price\":");
                                    buff_buff = TEXT_CUT(buff_buff, "\"");
                                    try { BITHUMB_HOGA_SET[1, index, i] = Convert.ToDouble(buff_buff.Substring(0, buff_buff.IndexOf("\""))); }
                                    catch { BITHUMB_HOGA_SET[1, index, i] = 0; enable = false; }
                                }
                                if (!enable) break;

                                buff = TEXT_CUT(result.ToString(), "asks");
                                buff_buff = buff.Substring(0, buff.IndexOf("]"));
                                for (i = 0; i < hoga_num; i++)
                                {
                                    if (!buff_buff.Contains("quantity")) { break; }
                                    buff_buff = TEXT_CUT(buff_buff, "quantity\":");
                                    buff_buff = TEXT_CUT(buff_buff, "\"");
                                    try { BITHUMB_HOGA_SET[2, index, i] = Convert.ToDouble(buff_buff.Substring(0, buff_buff.IndexOf("\""))); }
                                    catch { BITHUMB_HOGA_SET[2, index, i] = 0; enable = false; }
                                    if (!buff_buff.Contains("price")) { break; }
                                    buff_buff = TEXT_CUT(buff_buff, "price\":");
                                    buff_buff = TEXT_CUT(buff_buff, "\"");
                                    try { BITHUMB_HOGA_SET[0, index, i] = Convert.ToDouble(buff_buff.Substring(0, buff_buff.IndexOf("\""))); }
                                    catch { BITHUMB_HOGA_SET[0, index, i] = 0; enable = false; }
                                }
                            }
                        }
                    }
                    DELAY(1);
                }
                else enable = false;

                if (enable)
                {
                    String[,] res = new String[2, BB_COUNT];
                    for (i = 0; i < BB_COUNT; i++)
                    {
                        res[0, i] = BITHUMB_HOGA_SET[0, i, 0].ToString();
                        res[1, i] = BITHUMB_HOGA_SET[1, i, 0].ToString();
                    }
                    SetGridData1bithumb(res);
                    MS_DELAY(500, dt);
                }
                else
                {
                    DELAY(1000);
                    SetText1(buff + "\r\n");
                }
            }
            //SetText1("Bithumb Process Stop\r\n");
        }
        private void BINANCE_ORDERBOOK()
        {
            //SetText1("Binance Process Start\r\n");
            while (SERVER)
            {
                DateTime dt = DateTime.Now;
                using (var client = new BinanceClient())
                {
                    int i = 0;
                    int j = 0;
                    string[,] bb_price = new string[2, BB_COUNT];
                    string[,] ub_price = new string[2, UB_COUNT];
                    var GetAllBookPrices = client.GetAllBookPrices();
                    if (GetAllBookPrices.Success)
                    {
                        for (i = 0; i < GetAllBookPrices.Data.Length; i++)
                        {
                            for (j = 0; j < BB_COUNT; j++)
                            {
                                if (GetAllBookPrices.Data[i].Symbol == dataGridView1.Rows[j].Cells[5].Value.ToString())
                                {
                                    double ask = Convert.ToDouble(GetAllBookPrices.Data[i].AskPrice);
                                    double bid = Convert.ToDouble(GetAllBookPrices.Data[i].BidPrice);
                                    bb_price[0, j] = (ask > 10) ? Math.Round(ask, 4).ToString() : ask.ToString();
                                    bb_price[1, j] = (bid > 10) ? Math.Round(bid, 4).ToString() : bid.ToString();
                                    break;
                                }
                            }
                            for (j = 0; j < UB_COUNT; j++)
                            {
                                if (GetAllBookPrices.Data[i].Symbol == dataGridView2.Rows[j].Cells[5].Value.ToString())
                                {
                                    double ask = Convert.ToDouble(GetAllBookPrices.Data[i].AskPrice);
                                    double bid = Convert.ToDouble(GetAllBookPrices.Data[i].BidPrice);
                                    ub_price[0, j] = (ask > 10) ? Math.Round(ask, 4).ToString() : ask.ToString();
                                    ub_price[1, j] = (bid > 10) ? Math.Round(bid, 4).ToString() : bid.ToString();
                                    break;
                                }
                            }
                        }
                        SetGridData1binance(bb_price);
                        SetGridData2binance(ub_price);
                    }
                }
                MS_DELAY(500, dt);
            }
            //SetText1("Binance Process Stop\r\n");
        }
        private double[,] BINANCE_ORDERBOOK_SINGLE(string market, int hoga_num)
        {
            int i = 0;
            double[,] res = new double[4, HOGA_NUM];
            using (var client = new BinanceClient())
            {
                if (market != null)
                {
                    var GetAllBookPrices = client.GetOrderBook(market, hoga_num);
                    if (GetAllBookPrices.Success)
                    {
                        for (i = 0; i < HOGA_NUM; i++)
                        {
                            res[0, i] = Convert.ToDouble(GetAllBookPrices.Data.Asks[i].Price);
                            res[1, i] = Convert.ToDouble(GetAllBookPrices.Data.Bids[i].Price);
                            res[2, i] = Convert.ToDouble(GetAllBookPrices.Data.Asks[i].Quantity);
                            res[3, i] = Convert.ToDouble(GetAllBookPrices.Data.Bids[i].Quantity);
                        }
                    }
                }
            }
            return res;
        }
        private double[,,] BINANCE_SORT_ORDERBOOK(string[,] set, int index)
        {
            int i = 0;
            int j = 0;
            double[,,] res = new double[4, SORT_LIST_NUM, HOGA_NUM];
            using (var client = new BinanceClient())
            {
                for (j = 0; j < SORT_LIST_NUM; j++)
                {
                    if (set[j, index] != null)
                    {
                        var GetAllBookPrices = client.GetOrderBook(set[j, index], HOGA_NUM);
                        if (GetAllBookPrices.Success)
                        {
                            for (i = 0; i < HOGA_NUM; i++)
                            {
                                res[0, j, i] = Convert.ToDouble(GetAllBookPrices.Data.Asks[i].Price);
                                res[1, j, i] = Convert.ToDouble(GetAllBookPrices.Data.Bids[i].Price);
                                res[2, j, i] = Convert.ToDouble(GetAllBookPrices.Data.Asks[i].Quantity);
                                res[3, j, i] = Convert.ToDouble(GetAllBookPrices.Data.Bids[i].Quantity);
                                if (set[j, index] == "BTCUSDT")
                                {
                                    BINANCE_BTCUSDT_HOGA[0, i] = res[0, j, i];
                                    BINANCE_BTCUSDT_HOGA[1, i] = res[1, j, i];
                                    BINANCE_BTCUSDT_HOGA[2, i] = res[2, j, i];
                                    BINANCE_BTCUSDT_HOGA[3, i] = res[3, j, i];
                                }
                            }
                        }
                    }
                }
            }
            return res;
        }
        private double[,,] BITHUMB_SORT_ORDERBOOK(string[,] set)
        {
            double[,,] res = new double[4, SORT_LIST_NUM, HOGA_NUM];
            int i = 0;
            int j = 0;
            int k = 0;
            int index = 0;
            for (j = 0; j < SORT_LIST_NUM; j++)
            {
                if (set[0, j] != null)
                {
                    index = BITHUMB_INDEX(set[0, j]);
                    for (i = 0; i < HOGA_NUM; i++)
                        for (k = 0; k < 4; k++)
                            res[k, j, i] = BITHUMB_HOGA_SET[k, index, i];
                }
            }
            return res;
        }
        private double[,,] UPBIT_SORT_ORDERBOOK(string[] set)
        {
            double[,,] res = new double[4, SORT_LIST_NUM, HOGA_NUM];
            int i = 0;
            int j = 0;
            int k = 0;
            int index = 0;
            for (j = 0; j < SORT_LIST_NUM; j++)
            {
                if (set[j] != null)
                {
                    index = UPBIT_INDEX(set[j]);
                    for (i = 0; i < HOGA_NUM; i++)
                        for (k = 0; k < 4; k++)
                            res[k, j, i] = UPBIT_HOGA_SET[k, index, i];
                }
            }
            return res;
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
        private double[] LINEAR_REGRESSION(double[] y_set)
        {
            int i = 0;
            double xAvg = 0;
            double[] yAvg = new double[2];
            double[] v1 = new double[2];
            double v2 = 0;
            double[] x_set = new double[TIMENUM];
            double[] res = new double[4]; // div_a, div_b, div_a정규화


            double max = 0;
            double[] nom_y_set = new double[TIMENUM];
            for (i = 0; i < TIMENUM; i++) if (max < y_set[i]) max = y_set[i];
            double nom = 100 / max;
            for (i = 0; i < TIMENUM; i++) nom_y_set[i] = y_set[i] * nom;


            for (i = 0; i < TIMENUM; i++)
            {
                x_set[i] = i;
                xAvg += i;
                yAvg[0] += y_set[i];
                yAvg[1] += nom_y_set[i];
            }
            xAvg = xAvg / TIMENUM;
            yAvg[0] = yAvg[0] / TIMENUM;
            yAvg[1] = yAvg[1] / TIMENUM;
            for (i = 0; i < TIMENUM; i++)
            {
                v1[0] += (x_set[i] - xAvg) * (y_set[i] - yAvg[0]);
                v1[1] += (x_set[i] - xAvg) * (nom_y_set[i] - yAvg[1]);
                v2 += Math.Pow(x_set[i] - xAvg, 2);
            }
            res[0] = v1[0] / v2;
            res[2] = v1[1] / v2;
            res[1] = yAvg[0] - res[0] * xAvg;
            res[3] = yAvg[1] - res[2] * xAvg;
            return res;
        }
        private double[,] FIND_HOGA(bool buy, double[,,] hoga_set, int index)
        {
            int i = 0;
            double[,] res = new double[2, HOGA_NUM];

            for (i = 0; i < HOGA_NUM; i++)
            {
                if (buy)
                {
                    res[0, i] = hoga_set[0, index, i];
                    res[1, i] = hoga_set[2, index, i];
                }
                else
                {
                    res[0, i] = hoga_set[1, index, i];
                    res[1, i] = hoga_set[3, index, i];
                }
            }

            return res;
        }
        private int BITHUMB_INDEX(string coin)
        {
            int i = 0;
            for (i = 0; i < dataGridView1.Rows.Count; i++) if (dataGridView1.Rows[i].Cells[0].Value.ToString() == coin) return i;
            return i;
        }
        private int BINANCE_BB_INDEX(string coin)
        {
            int i = 0;
            for (i = 0; i < dataGridView1.Rows.Count; i++) if (dataGridView1.Rows[i].Cells[5].Value.ToString() == coin) return i;
            return i;
        }
        private int BINANCE_UB_INDEX(string coin)
        {
            int i = 0;
            for (i = 0; i < dataGridView2.Rows.Count; i++) if (dataGridView2.Rows[i].Cells[5].Value.ToString() == coin) return i;
            return i;
        }
        private int UPBIT_INDEX(string coin)
        {
            int i = 0;
            for (i = 0; i < dataGridView2.Rows.Count; i++) if (dataGridView2.Rows[i].Cells[0].Value.ToString() == coin) return i;
            return i;
        }
        private void CHART_BB_DATA_UP()
        {
            int i = 0;
            int j = 0;
            for (j = 0; j < TIMENUM - 1; j++)
            {
                for (i = 0; i < BB_COUNT; i++)
                {
                    CHART_BB[0, i, j] = CHART_BB[0, i, j + 1];
                    CHART_BB[1, i, j] = CHART_BB[1, i, j + 1];
                    CHART_BB_PRICE[0, 0, i, j] = CHART_BB_PRICE[0, 0, i, j + 1];
                    CHART_BB_PRICE[0, 1, i, j] = CHART_BB_PRICE[0, 1, i, j + 1];
                    CHART_BB_PRICE[1, 0, i, j] = CHART_BB_PRICE[1, 0, i, j + 1];
                    CHART_BB_PRICE[1, 1, i, j] = CHART_BB_PRICE[1, 1, i, j + 1];
                }
            }
            for (i = 0; i < BB_COUNT; i++)
            {
                CHART_BB[0, i, TIMENUM - 1] = Convert.ToDouble(dataGridView1.Rows[i].Cells[6].Value);
                CHART_BB[1, i, TIMENUM - 1] = Convert.ToDouble(dataGridView1.Rows[i].Cells[7].Value);
                CHART_BB_PRICE[0, 0, i, TIMENUM - 1] = Convert.ToDouble(dataGridView1.Rows[i].Cells[1].Value);
                CHART_BB_PRICE[0, 1, i, TIMENUM - 1] = Convert.ToDouble(dataGridView1.Rows[i].Cells[2].Value);
                CHART_BB_PRICE[1, 0, i, TIMENUM - 1] = Convert.ToDouble(dataGridView1.Rows[i].Cells[3].Value);
                CHART_BB_PRICE[1, 1, i, TIMENUM - 1] = Convert.ToDouble(dataGridView1.Rows[i].Cells[4].Value);
            }
        }
        private void CHART_UB_DATA_UP()
        {
            int i = 0;
            int j = 0;
            for (j = 0; j < TIMENUM - 1; j++)
            {
                for (i = 0; i < UB_COUNT; i++)
                {
                    CHART_UB[0, i, j] = CHART_UB[0, i, j + 1];
                    CHART_UB[1, i, j] = CHART_UB[1, i, j + 1];
                    CHART_UB_PRICE[0, 0, i, j] = CHART_UB_PRICE[0, 0, i, j + 1];
                    CHART_UB_PRICE[0, 1, i, j] = CHART_UB_PRICE[0, 1, i, j + 1];
                    CHART_UB_PRICE[1, 0, i, j] = CHART_UB_PRICE[1, 0, i, j + 1];
                    CHART_UB_PRICE[1, 1, i, j] = CHART_UB_PRICE[1, 1, i, j + 1];
                }
            }
            for (i = 0; i < UB_COUNT; i++)
            {
                CHART_UB[0, i, TIMENUM - 1] = Convert.ToDouble(dataGridView2.Rows[i].Cells[6].Value);
                CHART_UB[1, i, TIMENUM - 1] = Convert.ToDouble(dataGridView2.Rows[i].Cells[7].Value);
                CHART_UB_PRICE[0, 0, i, TIMENUM - 1] = Convert.ToDouble(dataGridView2.Rows[i].Cells[1].Value);
                CHART_UB_PRICE[0, 1, i, TIMENUM - 1] = Convert.ToDouble(dataGridView2.Rows[i].Cells[2].Value);
                CHART_UB_PRICE[1, 0, i, TIMENUM - 1] = Convert.ToDouble(dataGridView2.Rows[i].Cells[3].Value);
                CHART_UB_PRICE[1, 1, i, TIMENUM - 1] = Convert.ToDouble(dataGridView2.Rows[i].Cells[4].Value);
            }
        }
        private double[] LR(double val, int a, int b, int c)
        {
            int i = 0;
            double xAvg = 0;
            double[] yAvg = new double[2];
            double[] v1 = new double[2];
            double v2 = 0;
            double[] x_set = new double[TIMENUM];
            double[] y_set = new double[TIMENUM];
            double[] res = new double[4]; // div_a, div_b, div_a정규화

            for (i = 1; i < TIMENUM; i++) if (a > 1) y_set[i - 1] = CHART_UB_PRICE[a - 2, b, c, i]; else y_set[i - 1] = CHART_BB_PRICE[a, b, c, i];
            y_set[TIMENUM - 1] = val;

            double max = 0;
            double[] nom_y_set = new double[TIMENUM];
            for (i = 0; i < TIMENUM; i++) if (max < y_set[i]) max = y_set[i];
            double nom = 100 / max;
            for (i = 0; i < TIMENUM; i++) nom_y_set[i] = y_set[i] * nom;


            for (i = 0; i < TIMENUM; i++)
            {
                x_set[i] = i;
                xAvg += i;
                yAvg[0] += y_set[i];
                yAvg[1] += nom_y_set[i];
            }
            xAvg = xAvg / TIMENUM;
            yAvg[0] = yAvg[0] / TIMENUM;
            yAvg[1] = yAvg[1] / TIMENUM;
            for (i = 0; i < TIMENUM; i++)
            {
                v1[0] += (x_set[i] - xAvg) * (y_set[i] - yAvg[0]);
                v1[1] += (x_set[i] - xAvg) * (nom_y_set[i] - yAvg[1]);
                v2 += Math.Pow(x_set[i] - xAvg, 2);
            }
            res[0] = v1[0] / v2;
            res[2] = v1[1] / v2;
            res[1] = yAvg[0] - res[0] * xAvg;
            res[3] = yAvg[1] - res[2] * xAvg;
            return res;
        }
        private string[,,] SORT_COIN(string[,] griddata1, string[,] griddata2)
        {
            int i = 0;
            int j = 0;
            string[,,] res = new string[4, 2, SORT_LIST_NUM]; // grid1[0]-gird[5]-grid[5]-grid[0], BB-UB, SORT_LIST_NUM

            res[0, 0, 0] = dataGridView1.Rows[0].Cells[0].Value.ToString();
            res[1, 0, 0] = dataGridView1.Rows[0].Cells[5].Value.ToString();
            res[2, 0, 0] = dataGridView1.Rows[0].Cells[5].Value.ToString();
            res[3, 0, 0] = dataGridView1.Rows[0].Cells[0].Value.ToString();
            griddata1[0, 0] = "999999"; griddata1[1, 0] = "0";
            for (j = 1; j < SORT_LIST_NUM; j++)
            {
                int min_index = 0;
                int max_index = 0;
                double max = 0;
                double min = 999999;
                for (i = 0; i < BB_COUNT; i++)
                {
                    if (min > Convert.ToDouble(griddata1[0, i])) { min = Convert.ToDouble(griddata1[0, i]); min_index = i; }
                    if (max < Convert.ToDouble(griddata1[1, i])) { max = Convert.ToDouble(griddata1[1, i]); max_index = i; }
                }
                res[0, 0, j] = dataGridView1.Rows[min_index].Cells[0].Value.ToString();
                res[1, 0, j] = dataGridView1.Rows[min_index].Cells[5].Value.ToString();
                res[2, 0, j] = dataGridView1.Rows[max_index].Cells[5].Value.ToString();
                res[3, 0, j] = dataGridView1.Rows[max_index].Cells[0].Value.ToString();
                griddata1[0, min_index] = "999999"; griddata1[1, max_index] = "0";
            }

            res[0, 1, 0] = dataGridView2.Rows[0].Cells[0].Value.ToString();
            res[1, 1, 0] = dataGridView2.Rows[0].Cells[5].Value.ToString();
            res[2, 1, 0] = dataGridView2.Rows[0].Cells[5].Value.ToString();
            res[3, 1, 0] = dataGridView2.Rows[0].Cells[0].Value.ToString();
            griddata2[0, 0] = "999999"; griddata2[1, 0] = "0";
            for (j = 1; j < SORT_LIST_NUM; j++)
            {
                int min_index = 0;
                int max_index = 0;
                double max = 0;
                double min = 999999;
                for (i = 0; i < UB_COUNT; i++)
                {
                    if (min > Convert.ToDouble(griddata2[0, i])) { min = Convert.ToDouble(griddata2[0, i]); min_index = i; }
                    if (max < Convert.ToDouble(griddata2[1, i])) { max = Convert.ToDouble(griddata2[1, i]); max_index = i; }
                }
                res[0, 1, j] = dataGridView2.Rows[min_index].Cells[0].Value.ToString();
                res[1, 1, j] = dataGridView2.Rows[min_index].Cells[5].Value.ToString();
                res[2, 1, j] = dataGridView2.Rows[max_index].Cells[5].Value.ToString();
                res[3, 1, j] = dataGridView2.Rows[max_index].Cells[0].Value.ToString();
                griddata2[0, min_index] = "999999"; griddata2[1, max_index] = "0";
            }
            return res;
        }
        private string[,] DATAGRID_COIN_NAME_SORT(int x, int y)
        {
            int i = 0;
            string[,] res = new string[SORT_LIST_NUM, 12];
            for (i = 0; i < SORT_LIST_NUM; i++)
            {
                res[i, 0] = SORT_COIN_SET[x, y, i];
                res[i, 11] = SORT_COIN_SET[x + 1, y, i];
            }
            return res;
        }
        private double[] TRADE_BUY(double[,] hoga_set, double money, int hoga_num, double fee)
        {
            int i = 0;
            double[] res = new double[2];
            res[0] = money;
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
            res[1] *= (1 - fee);
            return res;
        }
        private double[] TRADE_SELL(double[,] hoga_set, double amount, int hoga_num, double fee)
        {
            int i = 0;
            double[] res = new double[2];
            res[0] = amount;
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
            res[1] *= (1 - fee);
            return res;
        }
        private double[] BITHUMB_BUY(double money, int hoga_num, int index)
        {
            int i = 0;
            double[] res = new double[2];
            res[0] = money;
            for (i = 0; i < hoga_num; i++)
            {
                if (res[0] < (BITHUMB_HOGA_SET[0, index, i] * BITHUMB_HOGA_SET[2, index, i]))
                {
                    res[1] += res[0] / BITHUMB_HOGA_SET[0, index, i];
                    res[0] = 0;
                    break;
                }
                else
                {
                    res[1] += BITHUMB_HOGA_SET[2, index, i];
                    res[0] -= BITHUMB_HOGA_SET[0, index, i] * BITHUMB_HOGA_SET[2, index, i];
                }
            }
            res[1] *= (1 - BITHUMB_TRADE_FEE);
            return res;
        }
        private double[] BITHUMB_SELL(double amount, int hoga_num, int index)
        {
            int i = 0;
            double[] res = new double[2];
            res[0] = amount;
            for (i = 0; i < hoga_num; i++)
            {
                if (res[0] < BITHUMB_HOGA_SET[3, index, i])
                {
                    res[1] += BITHUMB_HOGA_SET[1, index, i] * res[0];
                    res[0] = 0;
                    break;
                }
                else
                {
                    res[1] += BITHUMB_HOGA_SET[1, index, i] * BITHUMB_HOGA_SET[3, index, i];
                    res[0] -= BITHUMB_HOGA_SET[3, index, i];
                }
            }
            res[1] *= (1 - BITHUMB_TRADE_FEE);
            return res;
        }
        private double[] BINANCE_SELL(double[,,] hoga_set, double amount, int hoga_num, string market, int index)
        {
            int i = 0;
            double[] res = new double[2];
            res[0] = amount;

            for (i = 0; i < hoga_num; i++) // 해당코인판매
            {
                if (res[0] < hoga_set[3, index, i])
                {
                    res[1] += hoga_set[1, index, i] * res[0];
                    res[0] = 0;
                    break;
                }
                else
                {
                    res[1] += hoga_set[1, index, i] * hoga_set[3, index, i];
                    res[0] -= hoga_set[3, index, i];
                }
            }
            res[1] *= (1 - BINANCE_TRADE_FEE);

            if ((market != null) && (!market.Contains("USDT")) && (res[0] == 0)) // BTC로판매
            {
                res[0] = res[1];
                res[1] = 0;
                index = 0;
                for (i = 0; i < hoga_num; i++)
                {
                    if (res[0] < hoga_set[3, index, i])
                    {
                        res[1] += hoga_set[1, index, i] * res[0];
                        res[0] = 0;
                        break;
                    }
                    else
                    {
                        res[1] += hoga_set[1, index, i] * hoga_set[3, index, i];
                        res[0] -= hoga_set[3, index, i];
                    }
                }
                res[1] *= (1 - BINANCE_TRADE_FEE);
            }

            return res;
        }
        private double[] BINANCE_BUY(double[,,] hoga_set, double money, int hoga_num, string market, int index)
        {
            int i = 0;
            double[] res = new double[2];
            res[0] = money;
            res[1] = 0;
            if ((market != null) && !market.Contains("USDT")) // BTC구매
            {
                for (i = 0; i < hoga_num; i++)
                {
                    if (res[0] < (hoga_set[0, 0, i] * hoga_set[2, 0, i]))
                    {
                        res[1] += res[0] / hoga_set[0, 0, i];
                        res[0] = 0;
                        break;
                    }
                    else
                    {
                        res[1] += hoga_set[2, 0, i];
                        res[0] -= hoga_set[0, 0, i] * hoga_set[2, 0, i];
                    }
                }
                res[1] *= (1 - BINANCE_TRADE_FEE);
                if (res[0] == 0) { res[0] = res[1]; res[1] = 0; }
                else return res;
            }

            for (i = 0; i < hoga_num; i++) // 해당코인구매
            {
                if (res[0] < (hoga_set[0, index, i] * hoga_set[2, index, i]))
                {
                    res[1] += res[0] / hoga_set[0, index, i];
                    res[0] = 0;
                    break;
                }
                else
                {
                    res[1] += hoga_set[2, index, i];
                    res[0] -= hoga_set[0, index, i] * hoga_set[2, index, i];
                }
            }
            res[1] *= (1 - BINANCE_TRADE_FEE);
            return res;
        }
        private double[] UPBIT_BUY(double money, int hoga_num, string market, int index)
        {
            int i = 0;
            double[] res = new double[2];
            res[0] = money;
            res[1] = 0;
            if ((market != null) && !market.Contains("KRW")) // BTC구매
            {
                for (i = 0; i < hoga_num; i++)
                {
                    if (res[0] < (UPBIT_HOGA_SET[0, 0, i] * UPBIT_HOGA_SET[2, 0, i]))
                    {
                        res[1] += res[0] / UPBIT_HOGA_SET[0, 0, i];
                        res[0] = 0;
                        break;
                    }
                    else
                    {
                        res[1] += UPBIT_HOGA_SET[2, 0, i];
                        res[0] -= UPBIT_HOGA_SET[0, 0, i] * UPBIT_HOGA_SET[2, 0, i];
                    }
                }
                res[1] *= (1 - UPBIT_TRADE_FEE);
                if (res[0] == 0) { res[0] = res[1]; res[1] = 0; }
                else return res;
            }
            for (i = 0; i < hoga_num; i++)
            {
                if (res[0] < (UPBIT_HOGA_SET[0, index, i] * UPBIT_HOGA_SET[2, index, i]))
                {
                    res[1] += res[0] / UPBIT_HOGA_SET[0, index, i];
                    res[0] = 0;
                    break;
                }
                else
                {
                    res[1] += UPBIT_HOGA_SET[2, index, i];
                    res[0] -= UPBIT_HOGA_SET[0, index, i] * UPBIT_HOGA_SET[2, index, i];
                }
            }
            res[1] *= (1 - UPBIT_KRW_FEE);
            return res;
        }
        private double[] UPBIT_SELL(double amount, int hoga_num, string market, int index)
        {
            int i = 0;
            double[] res = new double[2];
            res[0] = amount;
            for (i = 0; i < hoga_num; i++)
            {
                if (res[0] < UPBIT_HOGA_SET[3, index, i])
                {
                    res[1] += UPBIT_HOGA_SET[1, index, i] * res[0];
                    res[0] = 0;
                    break;
                }
                else
                {
                    res[1] += UPBIT_HOGA_SET[1, index, i] * UPBIT_HOGA_SET[3, index, i];
                    res[0] -= UPBIT_HOGA_SET[3, index, i];
                }
            }
            res[1] *= (1 - UPBIT_KRW_FEE);

            if ((market != null) && (!market.Contains("KRW")) && (res[0] == 0)) // BTC로판매
            {
                res[0] = res[1];
                res[1] = 0;
                index = 0;
                for (i = 0; i < hoga_num; i++)
                {
                    if (res[0] < UPBIT_HOGA_SET[3, index, i])
                    {
                        res[1] += UPBIT_HOGA_SET[1, index, i] * res[0];
                        res[0] = 0;
                        break;
                    }
                    else
                    {
                        res[1] += UPBIT_HOGA_SET[1, index, i] * UPBIT_HOGA_SET[3, index, i];
                        res[0] -= UPBIT_HOGA_SET[3, index, i];
                    }
                }
                res[1] *= (1 - UPBIT_TRADE_FEE);
            }

            return res;
        }
        private int[,] SORT_INDEX(string[,] grid, bool minmax, int index) // false:min, true:max
        {
            int i = 0;
            int j = 0;
            int k = 0;
            int count = 0;
            double sum = 0;
            double best = 0;
            double[,] d_grid = new double[SORT_LIST_NUM, 12];
            int[,] res = new int[2, 5];
            for (i = 0; i < SORT_LIST_NUM; i++)
                for (j = 1; j < 11; j++)
                    d_grid[i, j] = ((grid[i, j] == "upbit") || (grid[i, j] == "binance") || (grid[i, j] == "bithumb")) ? 0 : Convert.ToDouble(grid[i, j]);

            for (i = 0; i < SORT_LIST_NUM; i++)
            {
                if (!minmax)
                {
                    best = 999999;
                    for (j = 1; j < 11; j++) if ((d_grid[i, j] != 0) && (best > d_grid[i, j])) best = d_grid[i, j];
                }
                else
                {
                    best = 0;
                    for (j = 1; j < 11; j++) if ((d_grid[i, j] != 0) && (best < d_grid[i, j])) best = d_grid[i, j];
                }
                if ((best != 0) && (best != 999999))
                {
                    sum += best;
                    count++;
                }
            }

            // 임계값을 조절하여 통장잔고 비율을 맞춘다
            double binance_bit_buy = Convert.ToDouble(dataGridView2.Rows[0].Cells[3].Value);
            double upbit_bit_sell = Convert.ToDouble(dataGridView2.Rows[0].Cells[2].Value);
            double[] total_money = new double[8];
            total_money[0] = Convert.ToDouble(textBox2.Text);
            total_money[1] = (Convert.ToDouble(textBox3.Text) / binance_bit_buy) * upbit_bit_sell;
            total_money[2] = Convert.ToDouble(textBox4.Text);
            total_money[3] = TRADE_KRW[0];
            total_money[4] = (TRADE_USDT[0] / binance_bit_buy) * upbit_bit_sell;
            total_money[5] = TRADE_KRW[1];
            total_money[6] = (TRADE_USDT[1] / binance_bit_buy) * upbit_bit_sell;
            total_money[7] = 0;
            for (i = 0; i < 7; i++) total_money[7] += total_money[i];
            double bithumb_bank = ((total_money[0] + total_money[4]) * 100 / total_money[7]) - 33.333;
            bithumb_bank = (bithumb_bank > 0) ? 0 : bithumb_bank;
            double binance_bank = ((total_money[1] + total_money[3] + total_money[5]) * 100 / total_money[7]) - 33.333;
            binance_bank = (binance_bank > 0) ? 0 : binance_bank;
            double upbit_bank = ((total_money[2] + total_money[6]) * 100 / total_money[7]) - 33.333;
            upbit_bank = (upbit_bank > 0) ? 0 : upbit_bank;
            double val = sum / count;
            if (index == 0) { val = Math.Round(val - binance_bank, 2); SetText7(val.ToString()); }      // 높이면 쪼인다(바이낸스 => 빗썸)
            else if (index == 1) { val = Math.Round(val + bithumb_bank, 2); SetText9(val.ToString()); } // 낮추면 쪼인다(빗썸 => 바이낸스)
            else if (index == 2) { val = Math.Round(val - binance_bank, 2); SetText8(val.ToString()); } // 높이면 쪼인다(바이낸스 => 업비트)
            else if (index == 3) { val = Math.Round(val + upbit_bank, 2); SetText10(val.ToString()); }  // 낮추면 쪼인다(업비트 => 바이낸스)

            for (k = 0; k < 5; k++)
            {
                if (!minmax) best = 999999; else best = 0;
                for (i = 0; i < SORT_LIST_NUM; i++)
                {
                    for (j = 1; j < 11; j++)
                    {
                        if ((!minmax) && (best >= d_grid[i, j]) && (d_grid[i, j] != 0)) { best = d_grid[i, j]; res[0, k] = j; res[1, k] = i; d_grid[i, j] = 0; }
                        if ((minmax) && (best <= d_grid[i, j]) && (d_grid[i, j] != 0)) { best = d_grid[i, j]; res[0, k] = j; res[1, k] = i; d_grid[i, j] = 0; }
                    }
                }
            }

            return res;
        }
        private void ORDER_REGISTER(int grid, int[,] x)
        {
            int i = 0;
            int j = 0;
            int index = 0;
            int money = 0;
            string[] coin = new string[2];
            string[] div = new string[4];
            double per = 0;
            
            int count = ((grid == 0)) || ((grid == 1)) ? dataGridView7.Rows.Count : dataGridView8.Rows.Count;
            double thershold = (grid == 0) ? Convert.ToDouble(textBox9.Text) : (grid == 1) ? Convert.ToDouble(textBox7.Text) : (grid == 2) ? Convert.ToDouble(textBox10.Text) : Convert.ToDouble(textBox8.Text);
            for (i = 0; i < SORT_LIST_NUM; i++)
            {
                bool chk = true;
                try
                {
                    if (grid == 0)
                    {
                        coin[0] = dataGridView3.Rows[x[1, i]].Cells[0].Value.ToString();
                        coin[1] = dataGridView3.Rows[x[1, i]].Cells[11].Value.ToString();
                        index = BITHUMB_INDEX(coin[0]);
                        per = Convert.ToDouble(dataGridView3.Rows[x[1, i]].Cells[x[0, i]].Value);
                        div[0] = dataGridView1.Rows[index].Cells[8].Value.ToString();
                        div[1] = dataGridView1.Rows[index].Cells[9].Value.ToString();
                        div[2] = dataGridView1.Rows[index].Cells[10].Value.ToString();
                        div[3] = dataGridView1.Rows[index].Cells[11].Value.ToString();
                        money = Convert.ToInt32(dataGridView3.Columns[x[0, i]].HeaderText) * 10000;
                        chk = (per < thershold);
                        for (j = 0; j < count; j++) if ((dataGridView7.Rows[j].Cells[0].Value.ToString() == coin[0]) && (dataGridView7.Rows[j].Cells[1].Value.ToString() == "대기")) chk = false;
                    }
                    else if (grid == 1)
                    {
                        coin[0] = dataGridView4.Rows[x[1, i]].Cells[0].Value.ToString();
                        coin[1] = dataGridView4.Rows[x[1, i]].Cells[11].Value.ToString();
                        index = BINANCE_BB_INDEX(coin[0]);
                        per = Convert.ToDouble(dataGridView4.Rows[x[1, i]].Cells[x[0, i]].Value);
                        div[0] = dataGridView1.Rows[index].Cells[8].Value.ToString();
                        div[1] = dataGridView1.Rows[index].Cells[9].Value.ToString();
                        div[2] = dataGridView1.Rows[index].Cells[10].Value.ToString();
                        div[3] = dataGridView1.Rows[index].Cells[11].Value.ToString();
                        money = Convert.ToInt32(dataGridView4.Columns[x[0, i]].HeaderText);
                        chk = (per > thershold);
                        for (j = 0; j < count; j++) if ((dataGridView7.Rows[j].Cells[0].Value.ToString() == coin[0]) && (dataGridView7.Rows[j].Cells[1].Value.ToString() == "대기")) chk = false;
                    }
                    else if (grid == 2)
                    {
                        coin[0] = dataGridView5.Rows[x[1, i]].Cells[0].Value.ToString();
                        coin[1] = dataGridView5.Rows[x[1, i]].Cells[11].Value.ToString();
                        index = UPBIT_INDEX(coin[0]);
                        per = Convert.ToDouble(dataGridView5.Rows[x[1, i]].Cells[x[0, i]].Value);
                        div[0] = dataGridView2.Rows[index].Cells[8].Value.ToString();
                        div[1] = dataGridView2.Rows[index].Cells[9].Value.ToString();
                        div[2] = dataGridView2.Rows[index].Cells[10].Value.ToString();
                        div[3] = dataGridView2.Rows[index].Cells[11].Value.ToString();
                        money = Convert.ToInt32(dataGridView5.Columns[x[0, i]].HeaderText) * 10000;
                        chk = (per < thershold);
                        for (j = 0; j < count; j++) if ((dataGridView8.Rows[j].Cells[0].Value.ToString() == coin[0]) && (dataGridView8.Rows[j].Cells[1].Value.ToString() == "대기")) chk = false;
                    }
                    else if (grid == 3)
                    {
                        coin[0] = dataGridView6.Rows[x[1, i]].Cells[0].Value.ToString();
                        coin[1] = dataGridView6.Rows[x[1, i]].Cells[11].Value.ToString();
                        index = BINANCE_UB_INDEX(coin[0]);
                        per = Convert.ToDouble(dataGridView6.Rows[x[1, i]].Cells[x[0, i]].Value);
                        div[0] = dataGridView2.Rows[index].Cells[8].Value.ToString();
                        div[1] = dataGridView2.Rows[index].Cells[9].Value.ToString();
                        div[2] = dataGridView2.Rows[index].Cells[10].Value.ToString();
                        div[3] = dataGridView2.Rows[index].Cells[11].Value.ToString();
                        money = Convert.ToInt32(dataGridView6.Columns[x[0, i]].HeaderText);
                        chk = (per > thershold);
                        for (j = 0; j < count; j++) if ((dataGridView8.Rows[j].Cells[0].Value.ToString() == coin[0]) && (dataGridView8.Rows[j].Cells[1].Value.ToString() == "대기")) chk = false;
                    }
                }
                catch { chk = false; }
                if (chk)
                {
                    string[] data_setup = new string[13];
                    data_setup[0] = coin[0];            // 구매코인
                    data_setup[1] = "대기";             // 상태
                    data_setup[2] = per.ToString();     // 기대수익
                    data_setup[3] = div[0];             // 구매Ask Div
                    data_setup[4] = div[1];             // 구매Bid Div
                    data_setup[5] = div[2];             // 판매Ask Div
                    data_setup[6] = div[3];             // 판매Bid Div
                    data_setup[7] = money.ToString();   // 투자원금
                    data_setup[8] = "0";                // 구매갯수
                    data_setup[9] = "0";                // 판매갯수
                    data_setup[10] = "0";               // 회수금액
                    data_setup[11] = coin[1];           // 판매코인
                    data_setup[12] = "";                // 시간
                    if (grid == 0)      AddGridData7(data_setup, 0);
                    else if (grid == 1) AddGridData7(data_setup, 1);
                    else if (grid == 2) AddGridData8(data_setup, 2);
                    else if (grid == 3) AddGridData8(data_setup, 1);
                    break;
                }
            }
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

        // THREAD
        double[] TRADE_KRW = new double[2];
        double[] TRADE_USDT = new double[2];
        int[] INDEX_FOR_CHART = new int[4];
        private void SORT_PROCESS()
        {
            while (SERVER)
            {
                DateTime dt = DateTime.Now;
                int i = 0;
                int[] index_buff = new int[2];
                double[] div = new double[2];
                double[] minmax = new double[2];
                double[] best_lr0 = new double[4];
                double[] best_lr1 = new double[4];
                double[] best_lr2 = new double[4];
                double[] best_lr3 = new double[4];
                double[] best_lr4 = new double[4];
                double[] best_lr5 = new double[4];
                double[] best_lr6 = new double[4];
                double[] best_lr7 = new double[4];
                string[,] grid1data = new string[6, BB_COUNT];
                string[,] grid2data = new string[6, UB_COUNT];

                // BB_SET
                minmax[0] = 999999; minmax[1] = 0;
                for (i = 0; i < dataGridView1.Rows.Count; i++)
                {
                    if ((dataGridView1.Rows[i].Cells[0].Value != null) && (dataGridView1.Rows[i].Cells[5].Value != null))
                    {
                        // 코인, 거래가격
                        string bithumb_coin = dataGridView1.Rows[i].Cells[0].Value.ToString();
                        string binance_coin = dataGridView1.Rows[i].Cells[5].Value.ToString();
                        double bithumb_ask = Convert.ToDouble(dataGridView1.Rows[i].Cells[1].Value) * (1 + BITHUMB_TRADE_FEE);
                        double bithumb_bid = Convert.ToDouble(dataGridView1.Rows[i].Cells[2].Value) * (1 - BITHUMB_TRADE_FEE);
                        double binance_ask = (binance_coin.Contains("USDT")) ? Convert.ToDouble(dataGridView1.Rows[i].Cells[3].Value) * (1 + BINANCE_TRADE_FEE) : Convert.ToDouble(dataGridView1.Rows[i].Cells[3].Value) * Convert.ToDouble(dataGridView1.Rows[0].Cells[3].Value) * (1 + BINANCE_TRADE_FEE + BINANCE_TRADE_FEE);
                        double binance_bid = (binance_coin.Contains("USDT")) ? Convert.ToDouble(dataGridView1.Rows[i].Cells[4].Value) * (1 - BINANCE_TRADE_FEE) : Convert.ToDouble(dataGridView1.Rows[i].Cells[4].Value) * Convert.ToDouble(dataGridView1.Rows[0].Cells[4].Value) * (1 - BINANCE_TRADE_FEE - BINANCE_TRADE_FEE);

                        // 선형회귀
                        double[] bithumb_ask_lr = LR(Convert.ToDouble(dataGridView1.Rows[i].Cells[1].Value), 0, 0, i);
                        double[] bithumb_bid_lr = LR(Convert.ToDouble(dataGridView1.Rows[i].Cells[2].Value), 0, 1, i);
                        double[] binance_ask_lr = LR(Convert.ToDouble(dataGridView1.Rows[i].Cells[3].Value), 1, 0, i);
                        double[] binance_bid_lr = LR(Convert.ToDouble(dataGridView1.Rows[i].Cells[4].Value), 1, 1, i);

                        // datagrid1
                        grid1data[0, i] = (div[0] = Math.Round(bithumb_ask / binance_bid, 2)).ToString(); // USDT 구매가
                        grid1data[1, i] = (div[1] = Math.Round(bithumb_bid / binance_ask, 2)).ToString(); // USDT 판매가
                        grid1data[2, i] = bithumb_ask_lr[2].ToString();
                        grid1data[3, i] = bithumb_bid_lr[2].ToString();
                        grid1data[4, i] = binance_ask_lr[2].ToString();
                        grid1data[5, i] = binance_bid_lr[2].ToString();

                        // MIN MAX SET
                        if (minmax[0] > div[0]) { minmax[0] = div[0]; index_buff[0] = i; }
                        if (minmax[1] < div[1]) { minmax[1] = div[1]; index_buff[1] = i; }
                        if (INDEX_FOR_CHART[0] == i) { best_lr0 = bithumb_ask_lr; best_lr1 = bithumb_bid_lr; best_lr2 = binance_ask_lr; best_lr3 = binance_bid_lr; }
                        if (INDEX_FOR_CHART[1] == i) { best_lr4 = bithumb_ask_lr; best_lr5 = bithumb_bid_lr; best_lr6 = binance_ask_lr; best_lr7 = binance_bid_lr; }
                    }
                }
                SetGridData1Trans(grid1data, index_buff[0], index_buff[1]);
                CHART_BB_DATA_UP();
                Chart1(INDEX_FOR_CHART[0], INDEX_FOR_CHART[1]);
                Chart3(INDEX_FOR_CHART[0], best_lr0, best_lr1);
                Chart7(INDEX_FOR_CHART[0], best_lr2, best_lr3);
                Chart4(INDEX_FOR_CHART[1], best_lr6, best_lr7);
                Chart8(INDEX_FOR_CHART[1], best_lr4, best_lr5);

                // UB_SET
                minmax[0] = 999999; minmax[1] = 0;
                for (i = 0; i < dataGridView2.Rows.Count; i++)
                {
                    if ((dataGridView2.Rows[i].Cells[0].Value != null) && (dataGridView2.Rows[i].Cells[5].Value != null))
                    {
                        // 코인, 거래가격
                        string upbit_coin = dataGridView2.Rows[i].Cells[0].Value.ToString();
                        string binance_coin = dataGridView2.Rows[i].Cells[5].Value.ToString();
                        double upbit_ask = (upbit_coin.Contains("KRW")) ? Convert.ToDouble(dataGridView2.Rows[i].Cells[1].Value) * (1 + BITHUMB_TRADE_FEE) : Convert.ToDouble(dataGridView2.Rows[i].Cells[1].Value) * Convert.ToDouble(dataGridView2.Rows[0].Cells[1].Value) * (1 + BITHUMB_TRADE_FEE + BITHUMB_TRADE_FEE);
                        double upbit_bid = (upbit_coin.Contains("KRW")) ? Convert.ToDouble(dataGridView2.Rows[i].Cells[2].Value) * (1 - BITHUMB_TRADE_FEE) : Convert.ToDouble(dataGridView2.Rows[i].Cells[2].Value) * Convert.ToDouble(dataGridView2.Rows[0].Cells[2].Value) * (1 - BITHUMB_TRADE_FEE - BITHUMB_TRADE_FEE);
                        double binance_ask = (binance_coin.Contains("USDT")) ? Convert.ToDouble(dataGridView2.Rows[i].Cells[3].Value) * (1 + BINANCE_TRADE_FEE) : Convert.ToDouble(dataGridView2.Rows[i].Cells[3].Value) * Convert.ToDouble(dataGridView2.Rows[0].Cells[3].Value) * (1 + BINANCE_TRADE_FEE + BINANCE_TRADE_FEE);
                        double binance_bid = (binance_coin.Contains("USDT")) ? Convert.ToDouble(dataGridView2.Rows[i].Cells[4].Value) * (1 - BINANCE_TRADE_FEE) : Convert.ToDouble(dataGridView2.Rows[i].Cells[4].Value) * Convert.ToDouble(dataGridView2.Rows[0].Cells[4].Value) * (1 - BINANCE_TRADE_FEE - BINANCE_TRADE_FEE);

                        // 선형회귀
                        double[] upbit_ask_lr = LR(Convert.ToDouble(dataGridView2.Rows[i].Cells[1].Value), 2, 0, i);
                        double[] upbit_bid_lr = LR(Convert.ToDouble(dataGridView2.Rows[i].Cells[2].Value), 2, 1, i);
                        double[] binance_ask_lr = LR(Convert.ToDouble(dataGridView2.Rows[i].Cells[3].Value), 3, 0, i);
                        double[] binance_bid_lr = LR(Convert.ToDouble(dataGridView2.Rows[i].Cells[4].Value), 3, 1, i);

                        // datagrid2
                        grid2data[0, i] = (div[0] = Math.Round(upbit_ask / binance_bid, 2)).ToString();
                        grid2data[1, i] = (div[1] = Math.Round(upbit_bid / binance_ask, 2)).ToString();
                        grid2data[2, i] = upbit_ask_lr[2].ToString();
                        grid2data[3, i] = upbit_bid_lr[2].ToString();
                        grid2data[4, i] = binance_ask_lr[2].ToString();
                        grid2data[5, i] = binance_bid_lr[2].ToString();

                        // MIN MAX SET
                        if (minmax[0] > div[0]) { minmax[0] = div[0]; index_buff[0] = i; }
                        if (minmax[1] < div[1]) { minmax[1] = div[1]; index_buff[1] = i; }
                        if (INDEX_FOR_CHART[2] == i) { best_lr0 = upbit_ask_lr; best_lr1 = upbit_bid_lr; best_lr2 = binance_ask_lr; best_lr3 = binance_bid_lr; }
                        if (INDEX_FOR_CHART[3] == i) { best_lr4 = upbit_ask_lr; best_lr5 = upbit_bid_lr; best_lr6 = binance_ask_lr; best_lr7 = binance_bid_lr; }
                    }
                }
                SetGridData2Trans(grid2data, index_buff[0], index_buff[1]);
                CHART_UB_DATA_UP();
                Chart2(INDEX_FOR_CHART[2], INDEX_FOR_CHART[3]);
                Chart5(INDEX_FOR_CHART[2], best_lr0, best_lr1);
                Chart9(INDEX_FOR_CHART[2], best_lr2, best_lr3);
                Chart6(INDEX_FOR_CHART[3], best_lr6, best_lr7);
                Chart10(INDEX_FOR_CHART[3], best_lr4, best_lr5);

                SORT_COIN_SET = SORT_COIN(grid1data, grid2data); // MIN MAX SORT for DATAGRID 3, 4, 5, 6
                if (SORT_PROCESS_COUNT < TIMENUM) SORT_PROCESS_COUNT++;
                MS_DELAY(500, dt);
            }
        }
        private void SELECT_PROCESS()
        {
            while (SERVER)
            {
                DateTime dt = DateTime.Now;
                int list_count = 0;
                int money_count = 0;
                int[,] sort_index = new int[2, 5]; // x-y, 5
                double money = 0;
                double[] buy = new double[2];
                double[] sell = new double[2];
                double[,] gridbuff = new double[SORT_LIST_NUM, 12];
                double[,,] binance_hoga_set = new double[4, SORT_LIST_NUM, HOGA_NUM];

                string[,] grid3 = DATAGRID_COIN_NAME_SORT(0, 0); // SORT_LIST_NUM, 12
                binance_hoga_set = BINANCE_SORT_ORDERBOOK(grid3, 11);
                for (money_count = 1; money_count < 11; money_count++)
                {
                    money = Convert.ToDouble(dataGridView3.Columns[money_count].HeaderText) * 10000;
                    for (list_count = 0; list_count < SORT_LIST_NUM; list_count++)
                    {
                        int bithumb_index = BITHUMB_INDEX(grid3[list_count, 0]);
                        buy = BITHUMB_BUY(money, 5, bithumb_index);                                                     // 빗썸구매
                        buy[1] -= BITHUMB_TRANS_FEE[bithumb_index];                                                     // 빗썸전송수수료
                        if ((buy[0] == 0) && (buy[1] > 0))
                        {
                            sell = BINANCE_SELL(binance_hoga_set, buy[1], HOGA_NUM, grid3[list_count, 11], list_count); // 바이낸스판매
                            if ((sell[0] == 0) && (sell[1] > 0))
                            {
                                double val = money / sell[1];
                                grid3[list_count, money_count] = Math.Round(val, 2).ToString();
                            }
                            else grid3[list_count, money_count] = "binance";
                        }
                        else grid3[list_count, money_count] = "bithumb";
                    }
                }
                sort_index = SORT_INDEX(grid3, false, 0);
                INDEX_FOR_CHART[0] = (dataGridView3.Rows[sort_index[1, 0]].Cells[0].Value != null) ? BITHUMB_INDEX(dataGridView3.Rows[sort_index[1, 0]].Cells[0].Value.ToString()) : 0;
                SetGridData3(grid3, sort_index[1, 0], sort_index[0, 0]);
                if (SORT_PROCESS_COUNT == TIMENUM) ORDER_REGISTER(0, sort_index);
                if (SERVER) MS_DELAY(510, dt);

                if (SERVER)
                {
                    string[,] grid4 = DATAGRID_COIN_NAME_SORT(2, 0); // SORT_LIST_NUM, 12
                    binance_hoga_set = BINANCE_SORT_ORDERBOOK(grid4, 0);
                    for (money_count = 1; money_count < 11; money_count++)
                    {
                        money = Convert.ToDouble(dataGridView4.Columns[money_count].HeaderText);
                        for (list_count = 0; list_count < SORT_LIST_NUM; list_count++)
                        {
                            buy = BINANCE_BUY(binance_hoga_set, money, HOGA_NUM, grid4[list_count, 0], list_count);         // 바이낸스구매
                            buy[1] -= BINANCE_BB_TRANS_FEE[BINANCE_BB_INDEX(grid4[list_count, 0])];                         // 바이낸스전송수수료
                            if ((buy[0] == 0) && (buy[1] > 0))
                            {
                                sell = BITHUMB_SELL(buy[1], 5, BITHUMB_INDEX(grid4[list_count, 11]));                       // 빗썸판매
                                if ((sell[0] == 0) && (sell[1] > 0))
                                {
                                    double val = sell[1] / money;
                                    grid4[list_count, money_count] = Math.Round(val, 2).ToString();
                                }
                                else grid4[list_count, money_count] = "bithumb";
                            }
                            else grid4[list_count, money_count] = "binance";
                        }
                    }
                    sort_index = SORT_INDEX(grid4, true, 1);
                    INDEX_FOR_CHART[1] = (dataGridView4.Rows[sort_index[1, 0]].Cells[0].Value != null) ? BINANCE_BB_INDEX(dataGridView4.Rows[sort_index[1, 0]].Cells[0].Value.ToString()) : 0;
                    SetGridData4(grid4, sort_index[1, 0], sort_index[0, 0]);
                    if (SORT_PROCESS_COUNT == TIMENUM) ORDER_REGISTER(1, sort_index);
                }
                if (SERVER) MS_DELAY(1020, dt);

                if (SERVER)
                {
                    string[,] grid5 = DATAGRID_COIN_NAME_SORT(0, 1); // SORT_LIST_NUM, 12
                    binance_hoga_set = BINANCE_SORT_ORDERBOOK(grid5, 11);
                    for (money_count = 1; money_count < 11; money_count++)
                    {
                        money = Convert.ToDouble(dataGridView5.Columns[money_count].HeaderText) * 10000;
                        for (list_count = 0; list_count < SORT_LIST_NUM; list_count++)
                        {
                            int upbit_index = UPBIT_INDEX(grid5[list_count, 0]);
                            buy = UPBIT_BUY(money, HOGA_NUM, grid5[list_count, 0], upbit_index);                            // 업비트구매
                            buy[1] -= UPBIT_TRANS_FEE[upbit_index];                                                         // 업비트전송수수료
                            if ((buy[0] == 0) && (buy[1] > 0))
                            {
                                sell = BINANCE_SELL(binance_hoga_set, buy[1], HOGA_NUM, grid5[list_count, 11], list_count); // 바이낸스판매
                                if ((sell[0] == 0) && (sell[1] > 0))
                                {
                                    double val = money / sell[1];
                                    grid5[list_count, money_count] = Math.Round(val, 2).ToString();
                                }
                                else grid5[list_count, money_count] = "binance";
                            }
                            else grid5[list_count, money_count] = "upbit";
                        }
                    }
                    sort_index = SORT_INDEX(grid5, false, 2);
                    INDEX_FOR_CHART[2] = (dataGridView5.Rows[sort_index[1, 0]].Cells[0].Value != null) ? UPBIT_INDEX(dataGridView5.Rows[sort_index[1, 0]].Cells[0].Value.ToString()) : 0;
                    SetGridData5(grid5, sort_index[1, 0], sort_index[0, 0]);
                    if (SORT_PROCESS_COUNT == TIMENUM) ORDER_REGISTER(2, sort_index);
                }
                if (SERVER) MS_DELAY(1530, dt);

                if (SERVER)
                {
                    string[,] grid6 = DATAGRID_COIN_NAME_SORT(2, 1); // SORT_LIST_NUM, 12
                    binance_hoga_set = BINANCE_SORT_ORDERBOOK(grid6, 0);
                    for (money_count = 1; money_count < 11; money_count++)
                    {
                        money = Convert.ToDouble(dataGridView6.Columns[money_count].HeaderText);
                        for (list_count = 0; list_count < SORT_LIST_NUM; list_count++)
                        {
                            buy = BINANCE_BUY(binance_hoga_set, money, HOGA_NUM, grid6[list_count, 0], list_count);         // 바이낸스구매
                            buy[1] -= BINANCE_UB_TRANS_FEE[BINANCE_UB_INDEX(grid6[list_count, 0])];                         // 바이낸스전송수수료
                            if ((buy[0] == 0) && (buy[1] > 0))
                            {
                                sell = UPBIT_SELL(buy[1], 5, grid6[list_count, 11], UPBIT_INDEX(grid6[list_count, 11]));    // 업비트판매
                                if ((sell[0] == 0) && (sell[1] > 0))
                                {
                                    double val = sell[1] / money;
                                    grid6[list_count, money_count] = Math.Round(val, 2).ToString();
                                }
                                else grid6[list_count, money_count] = "upbit";
                            }
                            else grid6[list_count, money_count] = "binance";
                        }
                    }
                    sort_index = SORT_INDEX(grid6, true, 3);
                    INDEX_FOR_CHART[3] = (dataGridView6.Rows[sort_index[1, 0]].Cells[0].Value != null) ? BINANCE_UB_INDEX(dataGridView6.Rows[sort_index[1, 0]].Cells[0].Value.ToString()) : 0;
                    SetGridData6(grid6, sort_index[1, 0], sort_index[0, 0]);
                    if (SORT_PROCESS_COUNT == TIMENUM) ORDER_REGISTER(3, sort_index);
                }
                if (SERVER) MS_DELAY(2040, dt);

                double binance_bit_buy = Convert.ToDouble(dataGridView2.Rows[0].Cells[3].Value);
                double upbit_bit_sell = Convert.ToDouble(dataGridView2.Rows[0].Cells[2].Value);
                double[] total_money = new double[8];
                total_money[0] = Convert.ToDouble(textBox2.Text);
                total_money[1] = (Convert.ToDouble(textBox3.Text) / binance_bit_buy) * upbit_bit_sell;
                total_money[2] = Convert.ToDouble(textBox4.Text);
                total_money[3] = TRADE_KRW[0];
                total_money[4] = (TRADE_USDT[0] / binance_bit_buy) * upbit_bit_sell;
                total_money[5] = TRADE_KRW[1];
                total_money[6] = (TRADE_USDT[1] / binance_bit_buy) * upbit_bit_sell;
                total_money[7] = 0;
                for (int i = 0; i < 7; i++) total_money[7] += total_money[i];
                SetText5(MONEY_POINT(Math.Round(total_money[7], 0).ToString()));

            }
        }
        private void BB_TRADE_PROCESS()
        {
            while (SERVER)
            {
                DateTime dt = DateTime.Now;
                int i = 0;
                int j = 0;
                double krw = 0;
                double usdt = 0;
                // BITHUMB-BINANCE
                for (i = 0; i < dataGridView7.Rows.Count; i++)
                {
                    // 중복구매인지 확인 후 중복일 경우 앞서 구입한 코인을 팔고도 이윤이 나는지 검사
                    string market1 = dataGridView7.Rows[i].Cells[0].Value.ToString();
                    string market2 = dataGridView7.Rows[i].Cells[11].Value.ToString();
                    string condition = dataGridView7.Rows[i].Cells[1].Value.ToString();
                    string exp = dataGridView7.Rows[i].Cells[2].Value.ToString();
                    double money = Convert.ToDouble(dataGridView7.Rows[i].Cells[7].Value);
                    double reg_amount = 0;
                    double[] buy = new double[2];
                    double[] sell = new double[2];
                    for (j = 0; j < dataGridView7.Rows.Count; j++)
                        if (dataGridView7.Rows[j].Cells[1].Value.ToString() != "대기")
                            if ((i != j) && (market1 == dataGridView7.Rows[j].Cells[0].Value.ToString()))
                                reg_amount += Convert.ToDouble(dataGridView7.Rows[j].Cells[8].Value);

                    if (condition == "전송")
                    {
                        if (dataGridView7.Rows[i].Cells[0].Style.ForeColor == C_BITHUMB) krw += money;
                        else if (dataGridView7.Rows[i].Cells[0].Style.ForeColor == C_BINANCE) usdt += money;
                    }

                    switch (condition)
                    {
                        case "대기":
                            if (dataGridView7.Rows[i].Cells[0].Style.ForeColor == C_BITHUMB) // 빗썸시작
                            {
                                buy = BITHUMB_TRADE_BUY(money, reg_amount, 5, BITHUMB_INDEX(market1)); // 빗썸구매
                                if (buy[1] > 0)
                                {
                                    money -= buy[0]; // 원금 - 남은금액 = 구매한금액
                                    double[,] hoga = BINANCE_ORDERBOOK_SINGLE(market2, HOGA_NUM);
                                    sell = BINANCE_TRADE_SELL(hoga, buy[1], reg_amount, HOGA_NUM, market2); // 바이낸스판매
                                    if (sell[0] == 0)
                                    {
                                        double val = money / sell[1];
                                        if (val < Convert.ToDouble(textBox9.Text))
                                        {
                                            SetText2(MONEY_POINT(Math.Round(Convert.ToDouble(textBox2.Text.Replace(",", "")) - money, 0).ToString()));
                                            SetGridData7("전송", i, 1);
                                            SetGridData7(Math.Round(Convert.ToDouble(textBox9.Text), 2).ToString(), i, 2);
                                            SetGridData7(money.ToString(), i, 7);
                                            SetGridData7(buy[1].ToString(), i, 8);
                                            SetGridData7((DateTime.Now + WAIT_TRANS).ToString(), i, 12);
                                        }
                                        else RemoveGridData7(i);
                                    }
                                    else RemoveGridData7(i);
                                    if (SERVER) DELAY(500);
                                }
                                else RemoveGridData7(i);
                            }
                            else if (dataGridView7.Rows[i].Cells[0].Style.ForeColor == C_BINANCE) // 바이낸스시작
                            {
                                double[,] hoga = BINANCE_ORDERBOOK_SINGLE(market1, HOGA_NUM);
                                buy = BINANCE_TRADE_BUY(hoga, money, reg_amount, HOGA_NUM, market1); // 바이낸스구매
                                if (buy[1] > 0)
                                {
                                    money -= buy[0]; // 원금 - 남은금액 = 구매한금액
                                    sell = BITHUMB_TRADE_SELL(buy[1], reg_amount, 5, BITHUMB_INDEX(market2)); // 빗썸판매
                                    if (sell[0] == 0)
                                    {
                                        double val = sell[1] / money;
                                        if (val > Convert.ToDouble(textBox7.Text))
                                        {
                                            SetText3(MONEY_POINT(Math.Round(Convert.ToDouble(textBox3.Text.Replace(",", "")) - money, 2).ToString()));
                                            SetGridData7("전송", i, 1);
                                            SetGridData7(Math.Round(Convert.ToDouble(textBox7.Text), 2).ToString(), i, 2);
                                            SetGridData7(money.ToString(), i, 7);
                                            SetGridData7(buy[1].ToString(), i, 8);
                                            SetGridData7("0", i, 9);
                                            SetGridData7("0", i, 10);
                                            SetGridData7((DateTime.Now + WAIT_TRANS).ToString(), i, 12);
                                        }
                                        else RemoveGridData7(i);
                                    }
                                    else RemoveGridData7(i);
                                }
                                else RemoveGridData7(i);
                                if (SERVER) DELAY(500);
                            }
                            break;

                        case "전송":
                            if (DateTime.Now > Convert.ToDateTime(dataGridView7.Rows[i].Cells[12].Value))
                            {
                                if (dataGridView7.Rows[i].Cells[0].Style.ForeColor == C_BITHUMB) // 빗썸시작
                                {
                                    double amount = Convert.ToDouble(dataGridView7.Rows[i].Cells[8].Value);
                                    double done = Convert.ToDouble(dataGridView7.Rows[i].Cells[9].Value);
                                    double return_money = Convert.ToDouble(dataGridView7.Rows[i].Cells[10].Value);
                                    double[,] hoga = BINANCE_ORDERBOOK_SINGLE(market2, HOGA_NUM);
                                    sell = BINANCE_TRADE_SELL(hoga, amount, reg_amount, HOGA_NUM, market2); // 바이낸스판매
                                    if (sell[0] == 0)
                                    {
                                        return_money += sell[1];
                                        double val = Math.Round(money / return_money, 2);
                                        done += amount;
                                        SetGridData7(sell[0].ToString(), i, 8); // 남은갯수
                                        SetGridData7(done.ToString(), i, 9); // 판매갯수
                                        SetGridData7(return_money.ToString(), i, 10); // 회수금액
                                        SetText3(MONEY_POINT(Math.Round(Convert.ToDouble(textBox3.Text.Replace(",", "")) + Math.Round(return_money, 2), 2).ToString()));

                                        double[] divs = new double[4];
                                        divs[0] = Convert.ToDouble(dataGridView7.Rows[i].Cells[3].Value); // bithumb ask div
                                        divs[1] = Convert.ToDouble(dataGridView7.Rows[i].Cells[4].Value); // bithumb bid div
                                        divs[2] = Convert.ToDouble(dataGridView7.Rows[i].Cells[5].Value); // binance ask div
                                        divs[3] = Convert.ToDouble(dataGridView7.Rows[i].Cells[6].Value); // binance bid div
                                        for (j = 0; j < 4; j++) divs[j] = Math.Round(divs[j], 6);
                                        SetText6(DateTime.Now.ToString() + "	1	" + market1 + "	" + market2 + "	" + money + "	" + exp + "	" + val.ToString() + "	" + divs[0] + "	" + divs[1] + "	" + divs[2] + "	" + divs[3] + "\r\n");
                                        RemoveGridData7(i);
                                    }
                                    else
                                    {
                                        SetGridData7(sell[0].ToString(), i, 8); // 남은갯수
                                        SetGridData7((done + (amount - sell[0])).ToString(), i, 9); // 판매갯수
                                        SetGridData7((return_money + sell[1]).ToString(), i, 10); // 회수금액
                                    }
                                    DELAY(500);
                                }
                                else if (dataGridView7.Rows[i].Cells[0].Style.ForeColor == C_BINANCE) // 바이낸스시작
                                {
                                    double amount = Convert.ToDouble(dataGridView7.Rows[i].Cells[8].Value);
                                    double done = Convert.ToDouble(dataGridView7.Rows[i].Cells[9].Value);
                                    double return_money = Convert.ToDouble(dataGridView7.Rows[i].Cells[10].Value);
                                    sell = BITHUMB_TRADE_SELL(amount, reg_amount, HOGA_NUM, BITHUMB_INDEX(market2)); // 빗썸판매
                                    if (sell[0] == 0)
                                    {
                                        return_money += sell[1];
                                        double val = Math.Round(return_money / money, 2);
                                        done += amount;
                                        SetGridData7(sell[0].ToString(), i, 8); // 남은갯수
                                        SetGridData7(done.ToString(), i, 9); // 판매갯수
                                        SetGridData7(return_money.ToString(), i, 10); // 회수금액
                                        SetText2(MONEY_POINT(Math.Round(Convert.ToDouble(textBox2.Text.Replace(",", "")) + Math.Round(return_money, 2), 0).ToString()));

                                        double[] divs = new double[4];
                                        divs[0] = Convert.ToDouble(dataGridView7.Rows[i].Cells[5].Value); // binance ask div
                                        divs[1] = Convert.ToDouble(dataGridView7.Rows[i].Cells[6].Value); // binance bid div
                                        divs[2] = Convert.ToDouble(dataGridView7.Rows[i].Cells[3].Value); // bithumb ask div
                                        divs[3] = Convert.ToDouble(dataGridView7.Rows[i].Cells[4].Value); // bithumb bid div
                                        for (j = 0; j < 4; j++) divs[j] = Math.Round(divs[j], 6);
                                        SetText6(DateTime.Now.ToString() + "	-1	" + market1 + "	" + market2 + "	" + money + "	" + exp + "	" + val.ToString() + "	" + divs[0] + "	" + divs[1] + "	" + divs[2] + "	" + divs[3] + "\r\n");
                                        RemoveGridData7(i);
                                    }
                                    else
                                    {
                                        SetGridData7(sell[0].ToString(), i, 8); // 남은갯수
                                        SetGridData7((done + (amount - sell[0])).ToString(), i, 9); // 판매갯수
                                        SetGridData7((return_money + sell[1]).ToString(), i, 10); // 회수금액
                                    }
                                }
                            }
                            else // 수익율
                            {
                                if (dataGridView7.Rows[i].Cells[0].Style.ForeColor == C_BITHUMB) // 빗썸시작
                                {
                                    int index = BINANCE_BB_INDEX(dataGridView7.Rows[i].Cells[11].Value.ToString());
                                    double amount = Convert.ToDouble(dataGridView7.Rows[i].Cells[8].Value);
                                    double bb_binance_usdt = Convert.ToDouble(dataGridView1.Rows[index].Cells[4].Value) * amount;
                                    if (!dataGridView7.Rows[i].Cells[11].Value.ToString().Contains("USDT")) bb_binance_usdt *= Convert.ToDouble(dataGridView1.Rows[0].Cells[4].Value);
                                    bb_binance_usdt = money / bb_binance_usdt;
                                    double per = Math.Round((Convert.ToDouble(exp) - bb_binance_usdt) * 100 / bb_binance_usdt, 2);
                                    SetGridData7(per.ToString(), i, 13, true);
                                }
                                else if (dataGridView7.Rows[i].Cells[0].Style.ForeColor == C_BINANCE) // 바이낸스시작
                                {
                                    int index = BITHUMB_INDEX(dataGridView7.Rows[i].Cells[11].Value.ToString());
                                    double amount = Convert.ToDouble(dataGridView7.Rows[i].Cells[8].Value);
                                    double bithumb_krw = Convert.ToDouble(dataGridView1.Rows[index].Cells[2].Value) * amount;
                                    bithumb_krw = bithumb_krw / money;
                                    double per = Math.Round((bithumb_krw - Convert.ToDouble(exp)) * 100 / bithumb_krw, 2);
                                    SetGridData7(per.ToString(), i, 13, true);
                                }
                            }
                            break;

                        default:
                            RemoveGridData7(i);
                            break;
                    }
                }
                TRADE_KRW[0] = krw;
                TRADE_USDT[0] = usdt;
                SetText12("TRADE:" + dataGridView7.Rows.Count.ToString() + " KRW:" + krw + " USDT:" + usdt);
                MS_DELAY(1000, dt);
            }
        }
        private void UB_TRADE_PROCESS()
        {
            while (SERVER)
            {
                DateTime dt = DateTime.Now;
                int i = 0;
                int j = 0;
                double krw = 0;
                double usdt = 0;
                // UPBIT-BINANCE
                for (i = 0; i < dataGridView8.Rows.Count; i++)
                {
                    // 중복구매인지 확인 후 중복일 경우 앞서 구입한 코인을 팔고도 이윤이 나는지 검사
                    string market1 = dataGridView8.Rows[i].Cells[0].Value.ToString();
                    string market2 = dataGridView8.Rows[i].Cells[11].Value.ToString();
                    string condition = dataGridView8.Rows[i].Cells[1].Value.ToString();
                    string exp = dataGridView8.Rows[i].Cells[2].Value.ToString();
                    double money = Convert.ToDouble(dataGridView8.Rows[i].Cells[7].Value);
                    double reg_amount = 0;
                    double[] buy = new double[2];
                    double[] sell = new double[2];
                    for (j = 0; j < dataGridView8.Rows.Count; j++)
                        if (dataGridView8.Rows[j].Cells[1].Value.ToString() != "대기")
                            if ((i != j) && (market1 == dataGridView8.Rows[j].Cells[0].Value.ToString()))
                                reg_amount += Convert.ToDouble(dataGridView8.Rows[j].Cells[8].Value);

                    if (condition == "전송")
                    {
                        if (dataGridView8.Rows[i].Cells[0].Style.ForeColor == C_UPBIT) krw += money;
                        else if (dataGridView8.Rows[i].Cells[0].Style.ForeColor == C_BINANCE) usdt += money;
                    }

                    switch (condition)
                    {
                        case "대기":
                            if (dataGridView8.Rows[i].Cells[0].Style.ForeColor == C_UPBIT) // 업비트시작
                            {
                                buy = UPBIT_TRADE_BUY(money, reg_amount, HOGA_NUM, market1, UPBIT_INDEX(market1)); // 업비트구매
                                if (buy[1] > 0)
                                {
                                    money -= buy[0]; // 원금 - 남은금액 = 구매한금액
                                    double[,] hoga = BINANCE_ORDERBOOK_SINGLE(market2, HOGA_NUM);
                                    sell = BINANCE_TRADE_SELL(hoga, buy[1], reg_amount, HOGA_NUM, market2); // 바이낸스판매
                                    if (sell[0] == 0)
                                    {
                                        double val = money / sell[1];
                                        if (val < Convert.ToDouble(textBox10.Text))
                                        {
                                            SetText4(MONEY_POINT(Math.Round(Convert.ToDouble(textBox4.Text.Replace(",", "")) - money, 0).ToString()));
                                            SetGridData8("전송", i, 1);
                                            SetGridData8(Math.Round(Convert.ToDouble(textBox10.Text), 2).ToString(), i, 2);
                                            SetGridData8(money.ToString(), i, 7);
                                            SetGridData8(buy[1].ToString(), i, 8);
                                            SetGridData8("0", i, 9);
                                            SetGridData8("0", i, 10);
                                            SetGridData8((DateTime.Now + WAIT_TRANS).ToString(), i, 12);
                                        }
                                        else RemoveGridData8(i);
                                    }
                                    else RemoveGridData8(i);
                                    if (SERVER) DELAY(500);
                                }
                                else RemoveGridData8(i);
                            }
                            else if (dataGridView8.Rows[i].Cells[0].Style.ForeColor == C_BINANCE) // 바이낸스시작
                            {
                                double[,] hoga = BINANCE_ORDERBOOK_SINGLE(market1, HOGA_NUM);
                                buy = BINANCE_TRADE_BUY(hoga, money, reg_amount, HOGA_NUM, market1); // 바이낸스구매
                                if (buy[1] > 0)
                                {
                                    money -= buy[0]; // 원금 - 남은금액 = 구매한금액
                                    sell = UPBIT_TRADE_SELL(buy[1], reg_amount, HOGA_NUM, market2, UPBIT_INDEX(market2)); // 업비트판매
                                    if (sell[0] == 0)
                                    {
                                        double val = sell[1] / money;
                                        if (val > Convert.ToDouble(textBox8.Text))
                                        {
                                            SetText3(MONEY_POINT(Math.Round(Convert.ToDouble(textBox3.Text.Replace(",", "")) - money, 2).ToString()));
                                            SetGridData8("전송", i, 1);
                                            SetGridData8(Math.Round(Convert.ToDouble(textBox8.Text), 2).ToString(), i, 2);
                                            SetGridData8(money.ToString(), i, 7);
                                            SetGridData8(buy[1].ToString(), i, 8);
                                            SetGridData8("0", i, 9);
                                            SetGridData8("0", i, 10);
                                            SetGridData8((DateTime.Now + WAIT_TRANS).ToString(), i, 12);
                                        }
                                        else RemoveGridData8(i);
                                    }
                                    else RemoveGridData8(i);
                                }
                                else RemoveGridData8(i);
                                if (SERVER) DELAY(500);
                            }
                            break;

                        case "전송":
                            if (DateTime.Now > Convert.ToDateTime(dataGridView8.Rows[i].Cells[12].Value))
                            {
                                if (dataGridView8.Rows[i].Cells[0].Style.ForeColor == C_UPBIT) // 업비트시작
                                {
                                    double amount = Convert.ToDouble(dataGridView8.Rows[i].Cells[8].Value);
                                    double done = Convert.ToDouble(dataGridView8.Rows[i].Cells[9].Value);
                                    double return_money = Convert.ToDouble(dataGridView8.Rows[i].Cells[10].Value);
                                    double[,] hoga = BINANCE_ORDERBOOK_SINGLE(market2, HOGA_NUM);
                                    sell = BINANCE_TRADE_SELL(hoga, amount, reg_amount, HOGA_NUM, market2); // 바이낸스판매
                                    if (sell[0] == 0)
                                    {
                                        return_money += sell[1];
                                        double val = Math.Round(money / return_money, 2);
                                        done += amount;
                                        SetGridData8(sell[0].ToString(), i, 8); // 남은갯수
                                        SetGridData8(done.ToString(), i, 9); // 판매갯수
                                        SetGridData8(return_money.ToString(), i, 10); // 회수금액
                                        SetText3(MONEY_POINT(Math.Round(Convert.ToDouble(textBox3.Text.Replace(",", "")) + Math.Round(return_money, 2), 2).ToString()));

                                        double[] divs = new double[4];
                                        divs[0] = Convert.ToDouble(dataGridView8.Rows[i].Cells[3].Value); // upbit ask div
                                        divs[1] = Convert.ToDouble(dataGridView8.Rows[i].Cells[4].Value); // upbit bid div
                                        divs[2] = Convert.ToDouble(dataGridView8.Rows[i].Cells[5].Value); // binance ask div
                                        divs[3] = Convert.ToDouble(dataGridView8.Rows[i].Cells[6].Value); // binance bid div
                                        for (j = 0; j < 4; j++) divs[j] = Math.Round(divs[j], 6);
                                        SetText11(DateTime.Now.ToString() + "	1	" + market1 + "	" + market2 + "	" + money + "	" + exp + "	" + val.ToString() + "	" + divs[0] + "	" + divs[1] + "	" + divs[2] + "	" + divs[3] + "\r\n");
                                        RemoveGridData8(i);
                                    }
                                    else
                                    {
                                        SetGridData8(sell[0].ToString(), i, 8); // 남은갯수
                                        SetGridData8((done + (amount - sell[0])).ToString(), i, 9); // 판매갯수
                                        SetGridData8((return_money + sell[1]).ToString(), i, 10); // 회수금액
                                    }
                                    DELAY(500);
                                }
                                else if (dataGridView8.Rows[i].Cells[0].Style.ForeColor == C_BINANCE) // 바이낸스시작
                                {
                                    double amount = Convert.ToDouble(dataGridView8.Rows[i].Cells[8].Value);
                                    double done = Convert.ToDouble(dataGridView8.Rows[i].Cells[9].Value);
                                    double return_money = Convert.ToDouble(dataGridView8.Rows[i].Cells[10].Value);
                                    sell = UPBIT_TRADE_SELL(amount, reg_amount, HOGA_NUM, market2, UPBIT_INDEX(market2)); // 업비트판매
                                    if (sell[0] == 0)
                                    {
                                        return_money += sell[1];
                                        double val = Math.Round(return_money / money, 2);
                                        done += amount;
                                        SetGridData8(sell[0].ToString(), i, 8); // 남은갯수
                                        SetGridData8(done.ToString(), i, 9); // 판매갯수
                                        SetGridData8(return_money.ToString(), i, 10); // 회수금액
                                        SetText4(MONEY_POINT(Math.Round(Convert.ToDouble(textBox4.Text.Replace(",", "")) + Math.Round(return_money, 2), 0).ToString()));

                                        double[] divs = new double[4];
                                        divs[0] = Convert.ToDouble(dataGridView8.Rows[i].Cells[5].Value); // binance ask div
                                        divs[1] = Convert.ToDouble(dataGridView8.Rows[i].Cells[6].Value); // binance bid div
                                        divs[2] = Convert.ToDouble(dataGridView8.Rows[i].Cells[3].Value); // upbit ask div
                                        divs[3] = Convert.ToDouble(dataGridView8.Rows[i].Cells[4].Value); // upbit bid div
                                        for (j = 0; j < 4; j++) divs[j] = Math.Round(divs[j], 6);
                                        SetText11(DateTime.Now.ToString() + "	-1	" + market1 + "	" + market2 + "	" + money + "	" + exp + "	" + val.ToString() + "	" + divs[0] + "	" + divs[1] + "	" + divs[2] + "	" + divs[3] + "\r\n");
                                        RemoveGridData8(i);
                                    }
                                    else
                                    {
                                        SetGridData8(sell[0].ToString(), i, 8); // 남은갯수
                                        SetGridData8((done + (amount - sell[0])).ToString(), i, 9); // 판매갯수
                                        SetGridData8((return_money + sell[1]).ToString(), i, 10); // 회수금액
                                    }
                                }
                            }
                            else // 수익율
                            {
                                if (dataGridView8.Rows[i].Cells[0].Style.ForeColor == C_UPBIT) // 업비트시작
                                {
                                    int index = BINANCE_UB_INDEX(dataGridView8.Rows[i].Cells[11].Value.ToString());
                                    double amount = Convert.ToDouble(dataGridView8.Rows[i].Cells[8].Value);
                                    double ub_binance_usdt = Convert.ToDouble(dataGridView2.Rows[index].Cells[4].Value) * amount;
                                    if (!dataGridView8.Rows[i].Cells[11].Value.ToString().Contains("USDT")) ub_binance_usdt *= Convert.ToDouble(dataGridView2.Rows[0].Cells[4].Value);
                                    ub_binance_usdt = money / ub_binance_usdt;
                                    double per = Math.Round((Convert.ToDouble(exp) - ub_binance_usdt) * 100 / ub_binance_usdt, 2);
                                    SetGridData8(per.ToString(), i, 13, true);
                                }
                                else if (dataGridView8.Rows[i].Cells[0].Style.ForeColor == C_BINANCE) // 바이낸스시작
                                {
                                    int index = UPBIT_INDEX(dataGridView8.Rows[i].Cells[11].Value.ToString());
                                    double amount = Convert.ToDouble(dataGridView8.Rows[i].Cells[8].Value);
                                    double upbit_krw = Convert.ToDouble(dataGridView2.Rows[index].Cells[2].Value) * amount;
                                    upbit_krw = upbit_krw / money;
                                    double per = Math.Round((upbit_krw - Convert.ToDouble(exp)) * 100 / upbit_krw, 2);
                                    SetGridData8(per.ToString(), i, 13, true);
                                }
                            }
                            break;

                        default:
                            RemoveGridData8(i);
                            break;
                    }
                }
                TRADE_KRW[1] = krw;
                TRADE_USDT[1] = usdt;
                SetText13("TRADE:" + dataGridView8.Rows.Count.ToString() + " KRW:" + krw + " USDT:" + usdt);
                MS_DELAY(1000, dt);
            }
        }

        // FUNCTION
        private double[] BITHUMB_TRADE_BUY(double money, double reg_amount, int hoga_num, int index)
        {
            int i = 0;
            int j = 0;
            double[] res = new double[2];
            res[0] = money;

            // 호가덤프
            double[,] hoga_set = new double[4, hoga_num];
            for (i = 0; i < 4; i++)
                for (j = 0; j < hoga_num; j++)
                    hoga_set[i, j] = BITHUMB_HOGA_SET[i, index, j];

            // 이전구매물량소진
            for (i = 0; i < hoga_num; i++)
            {
                if (reg_amount < hoga_set[2, i])
                {
                    hoga_set[2, i] -= reg_amount;
                    break;
                }
                else
                {
                    reg_amount -= hoga_set[2, i];
                    hoga_set[2, i] = 0;
                }
            }

            // 구매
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
            res[1] *= (1 - BITHUMB_TRADE_FEE);
            return res;
        }
        private double[] BITHUMB_TRADE_SELL(double amount, double reg_amount, int hoga_num, int index)
        {
            int i = 0;
            int j = 0;
            double[] res = new double[2];
            res[0] = amount;

            // 호가덤프
            double[,] hoga_set = new double[4, hoga_num];
            for (i = 0; i < 4; i++)
                for (j = 0; j < hoga_num; j++)
                    hoga_set[i, j] = BITHUMB_HOGA_SET[i, index, j];

            // 이전구매물량소진
            for (i = 0; i < hoga_num; i++)
            {
                if (reg_amount < hoga_set[3, i])
                {
                    hoga_set[3, i] -= reg_amount;
                    break;
                }
                else
                {
                    reg_amount -= hoga_set[3, i];
                    hoga_set[3, i] = 0;
                }
            }

            // 판매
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
            res[1] *= (1 - BITHUMB_TRADE_FEE);
            return res;
        }
        private double[] UPBIT_TRADE_BUY(double money, double reg_amount, int hoga_num, string market, int index)
        {
            int i = 0;
            int j = 0;
            double[] res = new double[2];
            res[0] = money;
            res[1] = 0;

            // 호가덤프
            double[,] hoga_set = new double[4, hoga_num];
            for (i = 0; i < 4; i++)
                for (j = 0; j < hoga_num; j++)
                    hoga_set[i, j] = UPBIT_HOGA_SET[i, index, j];

            // 이전구매물량소진
            for (i = 0; i < hoga_num; i++)
            {
                if (reg_amount < hoga_set[2, i])
                {
                    hoga_set[2, i] -= reg_amount;
                    break;
                }
                else
                {
                    reg_amount -= hoga_set[2, i];
                    hoga_set[2, i] = 0;
                }
            }

            if ((market != null) && !market.Contains("KRW")) // BTC구매
            {
                for (i = 0; i < hoga_num; i++)
                {
                    if (res[0] < (UPBIT_HOGA_SET[0, 0, i] * UPBIT_HOGA_SET[2, 0, i]))
                    {
                        res[1] += res[0] / UPBIT_HOGA_SET[0, 0, i];
                        res[0] = 0;
                        break;
                    }
                    else
                    {
                        res[1] += UPBIT_HOGA_SET[2, 0, i];
                        res[0] -= UPBIT_HOGA_SET[0, 0, i] * UPBIT_HOGA_SET[2, 0, i];
                    }
                }
                res[1] *= (1 - UPBIT_TRADE_FEE);
                if (res[0] == 0) { res[0] = res[1]; res[1] = 0; }
                else return res;
            }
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
            res[1] *= (1 - UPBIT_KRW_FEE);
            return res;
        }
        private double[] UPBIT_TRADE_SELL(double amount, double reg_amount, int hoga_num, string market, int index)
        {
            int i = 0;
            int j = 0;
            double[] res = new double[2];
            res[0] = amount;

            // 호가덤프
            double[,] hoga_set = new double[4, hoga_num];
            for (i = 0; i < 4; i++)
                for (j = 0; j < hoga_num; j++)
                    hoga_set[i, j] = UPBIT_HOGA_SET[i, index, j];

            // 이전구매물량소진
            for (i = 0; i < hoga_num; i++)
            {
                if (reg_amount < hoga_set[3, i])
                {
                    hoga_set[3, i] -= reg_amount;
                    break;
                }
                else
                {
                    reg_amount -= hoga_set[3, i];
                    hoga_set[3, i] = 0;
                }
            }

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
            res[1] *= (1 - UPBIT_KRW_FEE);

            if ((market != null) && (!market.Contains("KRW"))) // BTC로판매
            {
                double buff = res[0];
                res[0] = res[1];
                res[1] = 0;
                for (i = 0; i < hoga_num; i++)
                {
                    if (res[0] < UPBIT_HOGA_SET[3, 0, i])
                    {
                        res[1] += UPBIT_HOGA_SET[1, 0, i] * res[0];
                        res[0] = 0;
                        break;
                    }
                    else
                    {
                        res[1] += UPBIT_HOGA_SET[1, 0, i] * UPBIT_HOGA_SET[3, 0, i];
                        res[0] -= UPBIT_HOGA_SET[3, 0, i];
                    }
                }
                if (res[0] != 0) res[1] += UPBIT_HOGA_SET[1, 0, hoga_num - 1] * res[0]; // 최대호가로 남은거 다 팔아버림(BTC한정)
                res[0] = buff;
                res[1] *= (1 - UPBIT_TRADE_FEE);
            }

            return res;
        }
        private double[] BINANCE_TRADE_BUY(double[,] hoga_set, double money, double reg_amount, int hoga_num, string market)
        {
            int i = 0;
            double[] res = new double[2];
            res[0] = money;
            res[1] = 0;

            for (i = 0; i < hoga_num; i++)
            {
                if (reg_amount < hoga_set[2, i])
                {
                    hoga_set[2, i] -= reg_amount;
                    break;
                }
                else
                {
                    reg_amount -= hoga_set[2, i];
                    hoga_set[2, i] = 0;
                }
            }

            if ((market != null) && !market.Contains("USDT")) // BTC구매
            {
                for (i = 0; i < hoga_num; i++)
                {
                    if (res[0] < (BINANCE_BTCUSDT_HOGA[0, i] * BINANCE_BTCUSDT_HOGA[2, i]))
                    {
                        res[1] += res[0] / BINANCE_BTCUSDT_HOGA[0, i];
                        res[0] = 0;
                        break;
                    }
                    else
                    {
                        res[1] += BINANCE_BTCUSDT_HOGA[2, i];
                        res[0] -= BINANCE_BTCUSDT_HOGA[0, i] * BINANCE_BTCUSDT_HOGA[2, i];
                    }
                }
                res[1] *= (1 - BINANCE_TRADE_FEE);
                if (res[0] == 0) { res[0] = res[1]; res[1] = 0; }
                else return res;
            }

            for (i = 0; i < hoga_num; i++) // 해당코인구매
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
        private double[] BINANCE_TRADE_SELL(double[,] hoga_set, double amount, double reg_amount, int hoga_num, string market)
        {
            int i = 0;
            double[] res = new double[2];
            res[0] = amount;

            for (i = 0; i < hoga_num; i++)
            {
                if (reg_amount < hoga_set[3, i])
                {
                    hoga_set[3, i] -= reg_amount;
                    break;
                }
                else
                {
                    reg_amount -= hoga_set[3, i];
                    hoga_set[3, i] = 0;
                }
            }

            for (i = 0; i < hoga_num; i++) // 해당코인판매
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

            if ((market != null) && (!market.Contains("USDT"))) // BTC로판매
            {
                double buff = res[0]; // 남은코인갯수
                res[0] = res[1];
                res[1] = 0;
                for (i = 0; i < hoga_num; i++)
                {
                    if (res[0] < BINANCE_BTCUSDT_HOGA[3, i])
                    {
                        res[1] += BINANCE_BTCUSDT_HOGA[1, i] * res[0];
                        res[0] = 0;
                        break;
                    }
                    else
                    {
                        res[1] += BINANCE_BTCUSDT_HOGA[1, i] * BINANCE_BTCUSDT_HOGA[3, i];
                        res[0] -= BINANCE_BTCUSDT_HOGA[3, i];
                    }
                }
                if (res[0] != 0) res[1] += BINANCE_BTCUSDT_HOGA[1, hoga_num - 1] * res[0]; // 최대호가로 남은거 다 팔아버림(BTC한정)
                res[0] = buff;
                res[1] *= (1 - BINANCE_TRADE_FEE);
            }

            return res;
        }
        
        // BUTTON
        private void button1_Click(object sender, EventArgs e)
        {
            int i = 0;
            if ((!SERVER) && (BB_COUNT > 0) && (UB_COUNT > 0))
            {
                SERVER = true;
                button1.BackColor = Color.Green;
                button1.ForeColor = Color.White;
                BITHUMB_TD = new Thread(BITHUMB_ORDERBOOK); BITHUMB_TD.Start();
                BINANCE_TD = new Thread(BINANCE_ORDERBOOK); BINANCE_TD.Start();
                UPBIT_CLIENT.Connect(); DELAY(200);
                string[] code = new string[UB_COUNT];
                for (i = 0; i < UB_COUNT; i++) code[i] = dataGridView2.Rows[i].Cells[0].Value.ToString();
                UPBIT_CLIENT.Send(UPBIT_REQUEST_DATA("{WEBSOCKET_TICKET}", 2, code));
                SORT_TD = new Thread(SORT_PROCESS); SORT_TD.Start(); DELAY(200);
                SELECT_TD = new Thread(SELECT_PROCESS); SELECT_TD.Start();
                BB_TRADE_TD = new Thread(BB_TRADE_PROCESS); BB_TRADE_TD.Start();
                UB_TRADE_TD = new Thread(UB_TRADE_PROCESS); UB_TRADE_TD.Start();
            }
        }
        private void button2_Click(object sender, EventArgs e)
        {
            if (SERVER)
            {
                SERVER = false;
                button1.BackColor = Color.Black;
                button1.ForeColor = C_CEN;
                UPBIT_CLIENT.Close();
            }
        }
        
        // INVOKE TEXT(DISPLAY)
        public delegate void SetTextCallback(string text);
        private void SetText1(string text)
        {
            if (this.textBox1.InvokeRequired) { SetTextCallback d = new SetTextCallback(SetText1); this.Invoke(d, new object[] { text }); }
            else this.textBox1.AppendText(text);
        }
        private void SetText2(string text)
        {
            if (this.textBox2.InvokeRequired) { SetTextCallback d = new SetTextCallback(SetText2); this.Invoke(d, new object[] { text }); }
            else this.textBox2.Text = text;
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
            else this.textBox6.AppendText(text);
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
            else this.textBox11.AppendText(text);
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
        private void SetLabel1(string text)
        {
            if (this.label1.InvokeRequired) { SetTextCallback d = new SetTextCallback(SetLabel1); this.Invoke(d, new object[] { text }); }
            else this.label1.Text = text;
        }
        private void SetLabel2(string text)
        {
            if (this.label2.InvokeRequired) { SetTextCallback d = new SetTextCallback(SetLabel2); this.Invoke(d, new object[] { text }); }
            else this.label2.Text = text;
        }
        private void SetLabel3(string text)
        {
            if (this.label3.InvokeRequired) { SetTextCallback d = new SetTextCallback(SetLabel3); this.Invoke(d, new object[] { text }); }
            else this.label3.Text = text;
        }
        private void SetLabel4(string text)
        {
            if (this.label4.InvokeRequired) { SetTextCallback d = new SetTextCallback(SetLabel4); this.Invoke(d, new object[] { text }); }
            else this.label4.Text = text;
        }
        private void SetLabel5(string text)
        {
            if (this.label5.InvokeRequired) { SetTextCallback d = new SetTextCallback(SetLabel5); this.Invoke(d, new object[] { text }); }
            else this.label5.Text = text;
        }
        private void SetLabel6(string text)
        {
            if (this.label6.InvokeRequired) { SetTextCallback d = new SetTextCallback(SetLabel6); this.Invoke(d, new object[] { text }); }
            else this.label6.Text = text;
        }
        private void SetLabel7(string text)
        {
            if (this.label7.InvokeRequired) { SetTextCallback d = new SetTextCallback(SetLabel7); this.Invoke(d, new object[] { text }); }
            else this.label7.Text = text;
        }
        private void SetLabel8(string text)
        {
            if (this.label8.InvokeRequired) { SetTextCallback d = new SetTextCallback(SetLabel8); this.Invoke(d, new object[] { text }); }
            else this.label8.Text = text;
        }
        private void SetLabel9(string text)
        {
            if (this.label9.InvokeRequired) { SetTextCallback d = new SetTextCallback(SetLabel9); this.Invoke(d, new object[] { text }); }
            else this.label9.Text = text;
        }
        private void SetLabel10(string text)
        {
            if (this.label10.InvokeRequired) { SetTextCallback d = new SetTextCallback(SetLabel10); this.Invoke(d, new object[] { text }); }
            else this.label10.Text = text;
        }
        private void SetLabel11(string text)
        {
            if (this.label11.InvokeRequired) { SetTextCallback d = new SetTextCallback(SetLabel11); this.Invoke(d, new object[] { text }); }
            else this.label11.Text = text;
        }
        private void SetLabel12(string text)
        {
            if (this.label12.InvokeRequired) { SetTextCallback d = new SetTextCallback(SetLabel12); this.Invoke(d, new object[] { text }); }
            else this.label12.Text = text;
        }
        private void SetLabel13(string text)
        {
            if (this.label13.InvokeRequired) { SetTextCallback d = new SetTextCallback(SetLabel13); this.Invoke(d, new object[] { text }); }
            else this.label13.Text = text;
        }
        private void SetLabel14(string text)
        {
            if (this.label14.InvokeRequired) { SetTextCallback d = new SetTextCallback(SetLabel14); this.Invoke(d, new object[] { text }); }
            else this.label14.Text = text;
        }
        private void SetLabel15(string text)
        {
            if (this.label15.InvokeRequired) { SetTextCallback d = new SetTextCallback(SetLabel15); this.Invoke(d, new object[] { text }); }
            else this.label15.Text = text;
        }
        private void SetLabel16(string text)
        {
            if (this.label16.InvokeRequired) { SetTextCallback d = new SetTextCallback(SetLabel16); this.Invoke(d, new object[] { text }); }
            else this.label16.Text = text;
        }
        private void SetLabel17(string text)
        {
            if (this.label17.InvokeRequired) { SetTextCallback d = new SetTextCallback(SetLabel17); this.Invoke(d, new object[] { text }); }
            else this.label17.Text = text;
        }
        private void SetLabel18(string text)
        {
            if (this.label18.InvokeRequired) { SetTextCallback d = new SetTextCallback(SetLabel18); this.Invoke(d, new object[] { text }); }
            else this.label18.Text = text;
        }
        private void SetLabel19(string text)
        {
            if (this.label19.InvokeRequired) { SetTextCallback d = new SetTextCallback(SetLabel19); this.Invoke(d, new object[] { text }); }
            else this.label19.Text = text;
        }
        private void SetLabel20(string text)
        {
            if (this.label20.InvokeRequired) { SetTextCallback d = new SetTextCallback(SetLabel20); this.Invoke(d, new object[] { text }); }
            else this.label20.Text = text;
        }
        public delegate void PixelGridDataCallback(string data, int i, int j);
        public delegate void PixelColorGridDataCallback(string data, int i, int j, bool chk);
        public delegate void CellGridDataCallback(string[] data, int j);
        public delegate void AddGridDataCallback(string[] data);
        public delegate void RemoveGridDataCallback(int i);
        public delegate void SetGridDataCallback(string[,] data);
        public delegate void MinmaxGridDataCallback(string[,] data, int min_index, int max_index);
        private void SetGridData1bithumb(string[,] data)
        {
            if (this.dataGridView1.InvokeRequired)
            {
                SetGridDataCallback d = new SetGridDataCallback(SetGridData1bithumb);
                this.Invoke(d, new object[] { data });
            }
            else
            {
                int i = 0;
                int cell_start = 1;
                Double[] val = new Double[2];
                for (i = 0; i < data.GetLength(1); i++)
                {
                    val[0] = Convert.ToDouble(dataGridView1.Rows[i].Cells[cell_start].Value);
                    val[1] = Convert.ToDouble(dataGridView1.Rows[i].Cells[cell_start + 1].Value);
                    if (Convert.ToDouble(data[0, i]) > val[0]) dataGridView1.Rows[i].Cells[cell_start].Style.ForeColor = C_UP;
                    else if (Convert.ToDouble(data[0, i]) < val[0]) dataGridView1.Rows[i].Cells[cell_start].Style.ForeColor = C_DOWN;
                    else dataGridView1.Rows[i].Cells[cell_start].Style.ForeColor = C_CEN;
                    if (Convert.ToDouble(data[1, i]) > val[1]) dataGridView1.Rows[i].Cells[cell_start + 1].Style.ForeColor = C_UP;
                    else if (Convert.ToDouble(data[1, i]) < val[1]) dataGridView1.Rows[i].Cells[cell_start + 1].Style.ForeColor = C_DOWN;
                    else dataGridView1.Rows[i].Cells[cell_start + 1].Style.ForeColor = C_CEN;
                    dataGridView1.Rows[i].Cells[cell_start].Value = data[0, i];
                    dataGridView1.Rows[i].Cells[cell_start + 1].Value = data[1, i];
                }
            }
        }
        private void SetGridData1binance(string[,] data)
        {
            if (this.dataGridView1.InvokeRequired)
            {
                SetGridDataCallback d = new SetGridDataCallback(SetGridData1binance);
                this.Invoke(d, new object[] { data });
            }
            else
            {
                int i = 0;
                int cell_start = 3;
                Double[] val = new Double[2];
                for (i = 0; i < data.GetLength(1); i++)
                {
                    val[0] = Convert.ToDouble(dataGridView1.Rows[i].Cells[cell_start].Value.ToString());
                    val[1] = Convert.ToDouble(dataGridView1.Rows[i].Cells[cell_start + 1].Value.ToString());
                    if (Convert.ToDouble(data[0, i]) > val[0]) dataGridView1.Rows[i].Cells[cell_start].Style.ForeColor = C_UP;
                    else if (Convert.ToDouble(data[0, i]) < val[0]) dataGridView1.Rows[i].Cells[cell_start].Style.ForeColor = C_DOWN;
                    else dataGridView1.Rows[i].Cells[cell_start].Style.ForeColor = C_CEN;
                    if (Convert.ToDouble(data[1, i]) > val[1]) dataGridView1.Rows[i].Cells[cell_start + 1].Style.ForeColor = C_UP;
                    else if (Convert.ToDouble(data[1, i]) < val[1]) dataGridView1.Rows[i].Cells[cell_start + 1].Style.ForeColor = C_DOWN;
                    else dataGridView1.Rows[i].Cells[cell_start + 1].Style.ForeColor = C_CEN;
                    dataGridView1.Rows[i].Cells[cell_start].Value = data[0, i];
                    dataGridView1.Rows[i].Cells[cell_start + 1].Value = data[1, i];
                }
            }
        }
        private void SetGridData1Trans(string[,] data, int min_index, int max_index)
        {
            if (this.dataGridView1.InvokeRequired)
            {
                MinmaxGridDataCallback d = new MinmaxGridDataCallback(SetGridData1Trans);
                this.Invoke(d, new object[] { data, min_index, max_index });
            }
            else
            {
                int i = 0;
                int j = 0;
                int cell_start = 6;
                Double[] val = new Double[2];
                for (i = 0; i < data.GetLength(1); i++)
                {
                    dataGridView1.Rows[i].Cells[6].Style.BackColor = Color.Black;
                    dataGridView1.Rows[i].Cells[7].Style.BackColor = Color.Black;

                    val[0] = Convert.ToDouble(dataGridView1.Rows[i].Cells[cell_start].Value);
                    val[1] = Convert.ToDouble(dataGridView1.Rows[i].Cells[cell_start + 1].Value);
                    if (Convert.ToDouble(data[0, i]) > val[0]) dataGridView1.Rows[i].Cells[cell_start].Style.ForeColor = C_UP;
                    else if (Convert.ToDouble(data[0, i]) < val[0]) dataGridView1.Rows[i].Cells[cell_start].Style.ForeColor = C_DOWN;
                    else dataGridView1.Rows[i].Cells[cell_start].Style.ForeColor = C_CEN;
                    if (Convert.ToDouble(data[1, i]) > val[1]) dataGridView1.Rows[i].Cells[cell_start + 1].Style.ForeColor = C_UP;
                    else if (Convert.ToDouble(data[1, i]) < val[1]) dataGridView1.Rows[i].Cells[cell_start + 1].Style.ForeColor = C_DOWN;
                    else dataGridView1.Rows[i].Cells[cell_start + 1].Style.ForeColor = C_CEN;
                    for (j = 0; j < 6; j++) dataGridView1.Rows[i].Cells[cell_start + j].Value = data[j, i];
                }
                dataGridView1.Rows[min_index].Cells[6].Style.BackColor = Color.DarkGreen;
                dataGridView1.Rows[max_index].Cells[7].Style.BackColor = Color.DarkGreen;
            }
        }
        private void SetGridData2binance(string[,] data)
        {
            if (this.dataGridView2.InvokeRequired)
            {
                SetGridDataCallback d = new SetGridDataCallback(SetGridData2binance);
                this.Invoke(d, new object[] { data });
            }
            else
            {
                int i = 0;
                int cell_start = 3;
                Double[] val = new Double[2];
                for (i = 0; i < data.GetLength(1); i++)
                {
                    val[0] = Convert.ToDouble(dataGridView2.Rows[i].Cells[cell_start].Value.ToString());
                    val[1] = Convert.ToDouble(dataGridView2.Rows[i].Cells[cell_start + 1].Value.ToString());
                    if (Convert.ToDouble(data[0, i]) > val[0]) dataGridView2.Rows[i].Cells[cell_start].Style.ForeColor = C_UP;
                    else if (Convert.ToDouble(data[0, i]) < val[0]) dataGridView2.Rows[i].Cells[cell_start].Style.ForeColor = C_DOWN;
                    else dataGridView2.Rows[i].Cells[cell_start].Style.ForeColor = C_CEN;
                    if (Convert.ToDouble(data[1, i]) > val[1]) dataGridView2.Rows[i].Cells[cell_start + 1].Style.ForeColor = C_UP;
                    else if (Convert.ToDouble(data[1, i]) < val[1]) dataGridView2.Rows[i].Cells[cell_start + 1].Style.ForeColor = C_DOWN;
                    else dataGridView2.Rows[i].Cells[cell_start + 1].Style.ForeColor = C_CEN;
                    dataGridView2.Rows[i].Cells[cell_start].Value = data[0, i];
                    dataGridView2.Rows[i].Cells[cell_start + 1].Value = data[1, i];
                }
            }
        }
        private void SetGridData2Trans(string[,] data, int min_index, int max_index)
        {
            if (this.dataGridView2.InvokeRequired)
            {
                MinmaxGridDataCallback d = new MinmaxGridDataCallback(SetGridData2Trans);
                this.Invoke(d, new object[] { data, min_index, max_index });
            }
            else
            {
                int i = 0;
                int j = 0;
                int cell_start = 6;
                Double[] val = new Double[2];
                for (i = 0; i < data.GetLength(1); i++)
                {
                    dataGridView2.Rows[i].Cells[6].Style.BackColor = Color.Black;
                    dataGridView2.Rows[i].Cells[7].Style.BackColor = Color.Black;

                    val[0] = Convert.ToDouble(dataGridView2.Rows[i].Cells[cell_start].Value);
                    val[1] = Convert.ToDouble(dataGridView2.Rows[i].Cells[cell_start + 1].Value);
                    if (Convert.ToDouble(data[0, i]) > val[0]) dataGridView2.Rows[i].Cells[cell_start].Style.ForeColor = C_UP;
                    else if (Convert.ToDouble(data[0, i]) < val[0]) dataGridView2.Rows[i].Cells[cell_start].Style.ForeColor = C_DOWN;
                    else dataGridView2.Rows[i].Cells[cell_start].Style.ForeColor = C_CEN;
                    if (Convert.ToDouble(data[1, i]) > val[1]) dataGridView2.Rows[i].Cells[cell_start + 1].Style.ForeColor = C_UP;
                    else if (Convert.ToDouble(data[1, i]) < val[1]) dataGridView2.Rows[i].Cells[cell_start + 1].Style.ForeColor = C_DOWN;
                    else dataGridView2.Rows[i].Cells[cell_start + 1].Style.ForeColor = C_CEN;
                    for (j = 0; j < 6; j++) dataGridView2.Rows[i].Cells[cell_start + j].Value = data[j, i];
                }
                dataGridView2.Rows[min_index].Cells[6].Style.BackColor = Color.DarkGreen;
                dataGridView2.Rows[max_index].Cells[7].Style.BackColor = Color.DarkGreen;
            }
        }
        private void SetGridData3(string[,] data, int x, int y)
        {
            if (this.dataGridView3.InvokeRequired)
            {
                MinmaxGridDataCallback d = new MinmaxGridDataCallback(SetGridData3);
                this.Invoke(d, new object[] { data, x, y });
            }
            else
            {
                int i = 0;
                int j = 0;
                for (j = 0; j < data.GetLength(1); j++)
                {
                    for (i = 0; i < data.GetLength(0); i++)
                    {
                        dataGridView3.Rows[i].Cells[j].Style.BackColor = Color.Black;
                        dataGridView3.Rows[i].Cells[j].Style.ForeColor = C_CEN;
                        dataGridView3.Rows[i].Cells[j].Value = data[i, j];
                        if (data[i, j] == "bithumb")
                        {
                            dataGridView3.Rows[i].Cells[j].Value = "0";
                            dataGridView3.Rows[i].Cells[j].Style.ForeColor = C_BITHUMB;
                        }
                        if (data[i, j] == "binance")
                        {
                            dataGridView3.Rows[i].Cells[j].Value = "0";
                            dataGridView3.Rows[i].Cells[j].Style.ForeColor = C_BINANCE;
                        }
                    }
                }
                dataGridView3.Rows[x].Cells[y].Style.BackColor = Color.DarkGreen;
            }
        }
        private void SetGridData4(string[,] data, int x, int y)
        {
            if (this.dataGridView4.InvokeRequired)
            {
                MinmaxGridDataCallback d = new MinmaxGridDataCallback(SetGridData4);
                this.Invoke(d, new object[] { data, x, y });
            }
            else
            {
                int i = 0;
                int j = 0;
                for (j = 0; j < data.GetLength(1); j++)
                {
                    for (i = 0; i < data.GetLength(0); i++)
                    {
                        dataGridView4.Rows[i].Cells[j].Style.BackColor = Color.Black;
                        dataGridView4.Rows[i].Cells[j].Style.ForeColor = C_CEN;
                        dataGridView4.Rows[i].Cells[j].Value = data[i, j];
                        if (data[i, j] == "bithumb")
                        {
                            dataGridView4.Rows[i].Cells[j].Value = "0";
                            dataGridView4.Rows[i].Cells[j].Style.ForeColor = C_BITHUMB;
                        }
                        if (data[i, j] == "binance")
                        {
                            dataGridView4.Rows[i].Cells[j].Value = "0";
                            dataGridView4.Rows[i].Cells[j].Style.ForeColor = C_BINANCE;
                        }
                    }
                }
                dataGridView4.Rows[x].Cells[y].Style.BackColor = Color.DarkGreen;
            }
        }
        private void SetGridData5(string[,] data, int x, int y)
        {
            if (this.dataGridView5.InvokeRequired)
            {
                MinmaxGridDataCallback d = new MinmaxGridDataCallback(SetGridData5);
                this.Invoke(d, new object[] { data, x, y });
            }
            else
            {
                int i = 0;
                int j = 0;
                for (j = 0; j < data.GetLength(1); j++)
                {
                    for (i = 0; i < data.GetLength(0); i++)
                    {
                        dataGridView5.Rows[i].Cells[j].Style.BackColor = Color.Black;
                        dataGridView5.Rows[i].Cells[j].Style.ForeColor = C_CEN;
                        dataGridView5.Rows[i].Cells[j].Value = data[i, j];
                        if (data[i, j] == "binance")
                        {
                            dataGridView5.Rows[i].Cells[j].Value = "0";
                            dataGridView5.Rows[i].Cells[j].Style.ForeColor = C_BINANCE;
                        }
                        if (data[i, j] == "upbit")
                        {
                            dataGridView5.Rows[i].Cells[j].Value = "0";
                            dataGridView5.Rows[i].Cells[j].Style.ForeColor = C_UPBIT;
                        }
                    }
                }
                dataGridView5.Rows[x].Cells[y].Style.BackColor = Color.DarkGreen;
            }
        }
        private void SetGridData6(string[,] data, int x, int y)
        {
            if (this.dataGridView6.InvokeRequired)
            {
                MinmaxGridDataCallback d = new MinmaxGridDataCallback(SetGridData6);
                this.Invoke(d, new object[] { data, x, y });
            }
            else
            {
                int i = 0;
                int j = 0;
                for (j = 0; j < data.GetLength(1); j++)
                {
                    for (i = 0; i < data.GetLength(0); i++)
                    {
                        dataGridView6.Rows[i].Cells[j].Style.BackColor = Color.Black;
                        dataGridView6.Rows[i].Cells[j].Style.ForeColor = C_CEN;
                        dataGridView6.Rows[i].Cells[j].Value = data[i, j];
                        if (data[i, j] == "binance")
                        {
                            dataGridView6.Rows[i].Cells[j].Value = "0";
                            dataGridView6.Rows[i].Cells[j].Style.ForeColor = C_BINANCE;
                        }
                        if (data[i, j] == "upbit")
                        {
                            dataGridView6.Rows[i].Cells[j].Value = "0";
                            dataGridView6.Rows[i].Cells[j].Style.ForeColor = C_UPBIT;
                        }
                    }
                }
                dataGridView6.Rows[x].Cells[y].Style.BackColor = Color.DarkGreen;
            }
        }
        private void AddGridData7(String[] data, int i)
        {
            if (this.dataGridView7.InvokeRequired)
            {
                CellGridDataCallback d = new CellGridDataCallback(AddGridData7);
                this.Invoke(d, new object[] { data, i });
            }
            else
            {
                dataGridView7.Rows.Add(data);
                dataGridView7.Rows[dataGridView7.Rows.Count - 1].Cells[0].Style.ForeColor = (i == 0) ? C_BITHUMB : (i == 2) ? C_UPBIT : C_BINANCE;
                dataGridView7.CurrentCell.Selected = false;
            }
        }
        private void RemoveGridData7(int i)
        {
            if (this.dataGridView7.InvokeRequired)
            {
                RemoveGridDataCallback d = new RemoveGridDataCallback(RemoveGridData7);
                this.Invoke(d, new object[] { i });
            }
            else
            {
                dataGridView7.Rows.Remove(dataGridView7.Rows[i]);
                if (dataGridView7.Rows.Count > 0) dataGridView7.CurrentCell.Selected = false;
            }
        }
        private void SetGridData7(string data, int i, int j)
        {
            if (this.dataGridView7.InvokeRequired)
            {
                PixelGridDataCallback d = new PixelGridDataCallback(SetGridData7);
                this.Invoke(d, new object[] { data, i, j });
            }
            else
            {
                dataGridView7.Rows[i].Cells[j].Value = data;
            }
        }
        private void SetGridData7(string data, int i, int j, bool chk)
        {
            if (this.dataGridView7.InvokeRequired)
            {
                PixelColorGridDataCallback d = new PixelColorGridDataCallback(SetGridData7);
                this.Invoke(d, new object[] { data, i, j, chk });
            }
            else
            {
                dataGridView7.Rows[i].Cells[j].Value = data;
                if (Convert.ToDouble(data) > 0) dataGridView7.Rows[i].Cells[j].Style.ForeColor = C_UP;
                else if (Convert.ToDouble(data) < 0) dataGridView7.Rows[i].Cells[j].Style.ForeColor = C_DOWN;
            }
        }
        private void AddGridData8(String[] data, int i)
        {
            if (this.dataGridView8.InvokeRequired)
            {
                CellGridDataCallback d = new CellGridDataCallback(AddGridData8);
                this.Invoke(d, new object[] { data, i });
            }
            else
            {
                dataGridView8.Rows.Add(data);
                dataGridView8.Rows[dataGridView8.Rows.Count - 1].Cells[0].Style.ForeColor = (i == 0) ? C_BITHUMB : (i == 2) ? C_UPBIT : C_BINANCE;
                dataGridView8.CurrentCell.Selected = false;
            }
        }
        private void RemoveGridData8(int i)
        {
            if (this.dataGridView8.InvokeRequired)
            {
                RemoveGridDataCallback d = new RemoveGridDataCallback(RemoveGridData8);
                this.Invoke(d, new object[] { i });
            }
            else
            {
                dataGridView8.Rows.Remove(dataGridView8.Rows[i]);
                if (dataGridView8.Rows.Count > 0) dataGridView8.CurrentCell.Selected = false;
            }
        }
        private void SetGridData8(string data, int i, int j)
        {
            if (this.dataGridView8.InvokeRequired)
            {
                PixelGridDataCallback d = new PixelGridDataCallback(SetGridData8);
                this.Invoke(d, new object[] { data, i, j });
            }
            else
            {
                dataGridView8.Rows[i].Cells[j].Value = data;
            }
        }
        private void SetGridData8(string data, int i, int j, bool chk)
        {
            if (this.dataGridView8.InvokeRequired)
            {
                PixelColorGridDataCallback d = new PixelColorGridDataCallback(SetGridData8);
                this.Invoke(d, new object[] { data, i, j, chk });
            }
            else
            {
                dataGridView8.Rows[i].Cells[j].Value = data;
                if (Convert.ToDouble(data) > 0) dataGridView8.Rows[i].Cells[j].Style.ForeColor = C_UP;
                else if (Convert.ToDouble(data) < 0) dataGridView8.Rows[i].Cells[j].Style.ForeColor = C_DOWN;
            }
        }

        public delegate void ChartCallback(int min_index, int max_index);
        public delegate void CharDivtCallback(int index, double[] best_ask_div, double[] best_bid_div);
        private void Chart1(int min_index, int max_index)
        {
            if (this.chart1.InvokeRequired)
            {
                ChartCallback d = new ChartCallback(Chart1);
                this.Invoke(d, new object[] { min_index, max_index });
            }
            else
            {
                int i = 0;
                double[] val = new double[4];
                chart1.Series[0].Points.Clear();
                chart1.Series[1].Points.Clear();
                double chart_center = (CHART_BB[0, min_index, TIMENUM - 1] + CHART_BB[1, max_index, TIMENUM - 1]) / 2;
                chart1.ChartAreas[0].AxisY.Maximum = chart_center * 1.05;
                chart1.ChartAreas[0].AxisY.Minimum = chart_center * 0.95;
                chart1.ChartAreas[0].AxisY.MajorGrid.Interval = chart_center * 0.01;
                if (chart_center > 0)
                {
                    for (i = 0; i < TIMENUM; i++)
                    {
                        chart1.Series[0].Points.AddXY(i, CHART_BB[0, min_index, i]); // 빗썸=>바이낸스(빗썸기준구매가)
                        chart1.Series[1].Points.AddXY(i, CHART_BB[1, max_index, i]); // 바이낸스=>빗썸(빗썸기준판매가)
                    }
                }
                SetLabel1("구매 : " + dataGridView1.Rows[min_index].Cells[0].Value.ToString() + " " + CHART_BB[0, min_index, TIMENUM - 1]);
                SetLabel2("판매 : " + dataGridView1.Rows[max_index].Cells[5].Value.ToString() + " " + CHART_BB[1, max_index, TIMENUM - 1]);
            }
        }
        private void Chart2(int min_index, int max_index)
        {
            if (this.chart2.InvokeRequired)
            {
                ChartCallback d = new ChartCallback(Chart2);
                this.Invoke(d, new object[] { min_index, max_index });
            }
            else
            {
                int i = 0;
                double[] val = new double[4];
                chart2.Series[0].Points.Clear();
                chart2.Series[1].Points.Clear();
                double chart_center = (CHART_UB[0, min_index, TIMENUM - 1] + CHART_UB[1, max_index, TIMENUM - 1]) / 2;
                chart2.ChartAreas[0].AxisY.Maximum = chart_center * 1.05;
                chart2.ChartAreas[0].AxisY.Minimum = chart_center * 0.95;
                chart2.ChartAreas[0].AxisY.MajorGrid.Interval = chart_center * 0.01;
                if (chart_center > 0)
                {
                    for (i = 0; i < TIMENUM; i++)
                    {
                        chart2.Series[0].Points.AddXY(i, CHART_UB[0, min_index, i]); // 빗썸=>바이낸스(빗썸기준구매가)
                        chart2.Series[1].Points.AddXY(i, CHART_UB[1, max_index, i]); // 바이낸스=>빗썸(빗썸기준판매가)
                    }
                }
                SetLabel3("구매 : " + dataGridView2.Rows[min_index].Cells[0].Value.ToString() + " " + CHART_UB[0, min_index, TIMENUM - 1]);
                SetLabel4("판매 : " + dataGridView2.Rows[max_index].Cells[5].Value.ToString() + " " + CHART_UB[1, max_index, TIMENUM - 1]);
            }
        }
        private void Chart3(int index, double[] best_ask_div, double[] best_bid_div)
        {
            if (this.chart3.InvokeRequired)
            {
                CharDivtCallback d = new CharDivtCallback(Chart3);
                this.Invoke(d, new object[] { index, best_ask_div, best_bid_div });
            }
            else
            {
                int i = 0;
                double[] val = new double[4];
                chart3.Series[0].Points.Clear();
                chart3.Series[1].Points.Clear();
                chart3.Series[2].Points.Clear();
                chart3.Series[3].Points.Clear();
                double chart_center = (CHART_BB_PRICE[0, 0, index, TIMENUM - 1] + CHART_BB_PRICE[0, 1, index, TIMENUM - 1]) / 2;
                chart3.ChartAreas[0].AxisY.Maximum = chart_center * 1.05;
                chart3.ChartAreas[0].AxisY.Minimum = chart_center * 0.95;
                chart3.ChartAreas[0].AxisY.MajorGrid.Interval = chart_center * 0.01;
                if (chart_center > 0)
                {
                    for (i = 0; i < TIMENUM; i++)
                    {
                        chart3.Series[0].Points.AddXY(i, CHART_BB_PRICE[0, 0, index, i]);
                        chart3.Series[1].Points.AddXY(i, CHART_BB_PRICE[0, 1, index, i]);
                        chart3.Series[2].Points.AddXY(i, i * best_ask_div[0] + best_ask_div[1]);
                        chart3.Series[3].Points.AddXY(i, i * best_bid_div[0] + best_bid_div[1]);
                    }
                }
                SetLabel5(dataGridView1.Rows[index].Cells[0].Value.ToString() + " " + CHART_BB_PRICE[0, 0, index, TIMENUM - 1].ToString() + " (" + Math.Round(best_ask_div[2], 10).ToString() + ")");
                SetLabel6(CHART_BB_PRICE[0, 1, index, TIMENUM - 1].ToString() + " (" + Math.Round(best_bid_div[2], 10).ToString() + ")");
            }
        }
        private void Chart7(int index, double[] best_ask_div, double[] best_bid_div)
        {
            if (this.chart7.InvokeRequired)
            {
                CharDivtCallback d = new CharDivtCallback(Chart7);
                this.Invoke(d, new object[] { index, best_ask_div, best_bid_div });
            }
            else
            {
                int i = 0;
                double[] val = new double[4];
                chart7.Series[0].Points.Clear();
                chart7.Series[1].Points.Clear();
                chart7.Series[2].Points.Clear();
                chart7.Series[3].Points.Clear();
                double chart_center = (CHART_BB_PRICE[1, 0, index, TIMENUM - 1] + CHART_BB_PRICE[1, 1, index, TIMENUM - 1]) / 2;
                chart7.ChartAreas[0].AxisY.Maximum = chart_center * 1.05;
                chart7.ChartAreas[0].AxisY.Minimum = chart_center * 0.95;
                chart7.ChartAreas[0].AxisY.MajorGrid.Interval = chart_center * 0.01;
                if (chart_center > 0)
                {
                    for (i = 0; i < TIMENUM; i++)
                    {
                        chart7.Series[0].Points.AddXY(i, CHART_BB_PRICE[1, 0, index, i]);
                        chart7.Series[1].Points.AddXY(i, CHART_BB_PRICE[1, 1, index, i]);
                        chart7.Series[2].Points.AddXY(i, i * best_ask_div[0] + best_ask_div[1]);
                        chart7.Series[3].Points.AddXY(i, i * best_bid_div[0] + best_bid_div[1]);
                    }
                }
                SetLabel13(CHART_BB_PRICE[1, 0, index, TIMENUM - 1].ToString() + " (" + Math.Round(best_ask_div[2], 10).ToString() + ")");
                SetLabel14(CHART_BB_PRICE[1, 1, index, TIMENUM - 1].ToString() + " (" + Math.Round(best_bid_div[2], 10).ToString() + ")");
            }
        }
        private void Chart4(int index, double[] best_ask_div, double[] best_bid_div)
        {
            if (this.chart4.InvokeRequired)
            {
                CharDivtCallback d = new CharDivtCallback(Chart4);
                this.Invoke(d, new object[] { index, best_ask_div, best_bid_div });
            }
            else
            {
                int i = 0;
                double[] val = new double[4];
                chart4.Series[0].Points.Clear();
                chart4.Series[1].Points.Clear();
                chart4.Series[2].Points.Clear();
                chart4.Series[3].Points.Clear();
                double chart_center = (CHART_BB_PRICE[1, 0, index, TIMENUM - 1] + CHART_BB_PRICE[1, 1, index, TIMENUM - 1]) / 2;
                chart4.ChartAreas[0].AxisY.Maximum = chart_center * 1.05;
                chart4.ChartAreas[0].AxisY.Minimum = chart_center * 0.95;
                chart4.ChartAreas[0].AxisY.MajorGrid.Interval = chart_center * 0.01;
                if (chart_center > 0)
                {
                    for (i = 0; i < TIMENUM; i++)
                    {
                        chart4.Series[0].Points.AddXY(i, CHART_BB_PRICE[1, 0, index, i]);
                        chart4.Series[1].Points.AddXY(i, CHART_BB_PRICE[1, 1, index, i]);
                        chart4.Series[2].Points.AddXY(i, i * best_ask_div[0] + best_ask_div[1]);
                        chart4.Series[3].Points.AddXY(i, i * best_bid_div[0] + best_bid_div[1]);
                    }
                }
                SetLabel7(dataGridView1.Rows[index].Cells[5].Value.ToString() + " " + CHART_BB_PRICE[1, 0, index, TIMENUM - 1].ToString() + " (" + Math.Round(best_ask_div[2], 10).ToString() + ")");
                SetLabel8(CHART_BB_PRICE[1, 1, index, TIMENUM - 1].ToString() + " (" + Math.Round(best_bid_div[2], 10).ToString() + ")");
            }
        }
        private void Chart8(int index, double[] best_ask_div, double[] best_bid_div)
        {
            if (this.chart8.InvokeRequired)
            {
                CharDivtCallback d = new CharDivtCallback(Chart8);
                this.Invoke(d, new object[] { index, best_ask_div, best_bid_div });
            }
            else
            {
                int i = 0;
                double[] val = new double[4];
                chart8.Series[0].Points.Clear();
                chart8.Series[1].Points.Clear();
                chart8.Series[2].Points.Clear();
                chart8.Series[3].Points.Clear();
                double chart_center = (CHART_BB_PRICE[0, 0, index, TIMENUM - 1] + CHART_BB_PRICE[0, 1, index, TIMENUM - 1]) / 2;
                chart8.ChartAreas[0].AxisY.Maximum = chart_center * 1.05;
                chart8.ChartAreas[0].AxisY.Minimum = chart_center * 0.95;
                chart8.ChartAreas[0].AxisY.MajorGrid.Interval = chart_center * 0.01;
                if (chart_center > 0)
                {
                    for (i = 0; i < TIMENUM; i++)
                    {
                        chart8.Series[0].Points.AddXY(i, CHART_BB_PRICE[0, 0, index, i]);
                        chart8.Series[1].Points.AddXY(i, CHART_BB_PRICE[0, 1, index, i]);
                        chart8.Series[2].Points.AddXY(i, i * best_ask_div[0] + best_ask_div[1]);
                        chart8.Series[3].Points.AddXY(i, i * best_bid_div[0] + best_bid_div[1]);
                    }
                }
                SetLabel15(CHART_BB_PRICE[0, 0, index, TIMENUM - 1].ToString() + " (" + Math.Round(best_ask_div[2], 10).ToString() + ")");
                SetLabel16(CHART_BB_PRICE[0, 1, index, TIMENUM - 1].ToString() + " (" + Math.Round(best_bid_div[2], 10).ToString() + ")");
            }
        }
        private void Chart5(int index, double[] best_ask_div, double[] best_bid_div)
        {
            if (this.chart5.InvokeRequired)
            {
                CharDivtCallback d = new CharDivtCallback(Chart5);
                this.Invoke(d, new object[] { index, best_ask_div, best_bid_div });
            }
            else
            {
                int i = 0;
                double[] val = new double[4];
                chart5.Series[0].Points.Clear();
                chart5.Series[1].Points.Clear();
                chart5.Series[2].Points.Clear();
                chart5.Series[3].Points.Clear();
                double chart_center = (CHART_UB_PRICE[0, 0, index, TIMENUM - 1] + CHART_UB_PRICE[0, 1, index, TIMENUM - 1]) / 2;
                chart5.ChartAreas[0].AxisY.Maximum = chart_center * 1.05;
                chart5.ChartAreas[0].AxisY.Minimum = chart_center * 0.95;
                chart5.ChartAreas[0].AxisY.MajorGrid.Interval = chart_center * 0.01;
                if (chart_center > 0)
                {
                    for (i = 0; i < TIMENUM; i++)
                    {
                        chart5.Series[0].Points.AddXY(i, CHART_UB_PRICE[0, 0, index, i]);
                        chart5.Series[1].Points.AddXY(i, CHART_UB_PRICE[0, 1, index, i]);
                        chart5.Series[2].Points.AddXY(i, i * best_ask_div[0] + best_ask_div[1]);
                        chart5.Series[3].Points.AddXY(i, i * best_bid_div[0] + best_bid_div[1]);
                    }
                }
                SetLabel9(dataGridView2.Rows[index].Cells[0].Value.ToString() + " " + CHART_UB_PRICE[0, 0, index, TIMENUM - 1].ToString() + " (" + Math.Round(best_ask_div[2], 10).ToString() + ")");
                SetLabel10(dataGridView2.Rows[index].Cells[0].Value.ToString() + " " + CHART_UB_PRICE[0, 1, index, TIMENUM - 1].ToString() + " (" + Math.Round(best_bid_div[2], 10).ToString() + ")");
            }
        }
        private void Chart9(int index, double[] best_ask_div, double[] best_bid_div)
        {
            if (this.chart9.InvokeRequired)
            {
                CharDivtCallback d = new CharDivtCallback(Chart9);
                this.Invoke(d, new object[] { index, best_ask_div, best_bid_div });
            }
            else
            {
                int i = 0;
                double[] val = new double[4];
                chart9.Series[0].Points.Clear();
                chart9.Series[1].Points.Clear();
                chart9.Series[2].Points.Clear();
                chart9.Series[3].Points.Clear();
                double chart_center = (CHART_UB_PRICE[1, 0, index, TIMENUM - 1] + CHART_UB_PRICE[1, 1, index, TIMENUM - 1]) / 2;
                chart9.ChartAreas[0].AxisY.Maximum = chart_center * 1.05;
                chart9.ChartAreas[0].AxisY.Minimum = chart_center * 0.95;
                chart9.ChartAreas[0].AxisY.MajorGrid.Interval = chart_center * 0.01;
                if (chart_center > 0)
                {
                    for (i = 0; i < TIMENUM; i++)
                    {
                        chart9.Series[0].Points.AddXY(i, CHART_UB_PRICE[1, 0, index, i]);
                        chart9.Series[1].Points.AddXY(i, CHART_UB_PRICE[1, 1, index, i]);
                        chart9.Series[2].Points.AddXY(i, i * best_ask_div[0] + best_ask_div[1]);
                        chart9.Series[3].Points.AddXY(i, i * best_bid_div[0] + best_bid_div[1]);
                    }
                }
                SetLabel17(CHART_UB_PRICE[1, 0, index, TIMENUM - 1].ToString() + " (" + Math.Round(best_ask_div[2], 10).ToString() + ")");
                SetLabel18(CHART_UB_PRICE[1, 1, index, TIMENUM - 1].ToString() + " (" + Math.Round(best_bid_div[2], 10).ToString() + ")");
            }
        }
        private void Chart6(int index, double[] best_ask_div, double[] best_bid_div)
        {
            if (this.chart6.InvokeRequired)
            {
                CharDivtCallback d = new CharDivtCallback(Chart6);
                this.Invoke(d, new object[] { index, best_ask_div, best_bid_div });
            }
            else
            {
                int i = 0;
                double[] val = new double[4];
                chart6.Series[0].Points.Clear();
                chart6.Series[1].Points.Clear();
                chart6.Series[2].Points.Clear();
                chart6.Series[3].Points.Clear();
                double chart_center = (CHART_UB_PRICE[1, 0, index, TIMENUM - 1] + CHART_UB_PRICE[1, 1, index, TIMENUM - 1]) / 2;
                chart6.ChartAreas[0].AxisY.Maximum = chart_center * 1.05;
                chart6.ChartAreas[0].AxisY.Minimum = chart_center * 0.95;
                chart6.ChartAreas[0].AxisY.MajorGrid.Interval = chart_center * 0.01;
                if (chart_center > 0)
                {
                    for (i = 0; i < TIMENUM; i++)
                    {
                        chart6.Series[0].Points.AddXY(i, CHART_UB_PRICE[1, 0, index, i]);
                        chart6.Series[1].Points.AddXY(i, CHART_UB_PRICE[1, 1, index, i]);
                        chart6.Series[2].Points.AddXY(i, i * best_ask_div[0] + best_ask_div[1]);
                        chart6.Series[3].Points.AddXY(i, i * best_bid_div[0] + best_bid_div[1]);
                    }
                }
                SetLabel11(dataGridView2.Rows[index].Cells[5].Value.ToString() + " " + CHART_UB_PRICE[1, 0, index, TIMENUM - 1].ToString() + " (" + Math.Round(best_ask_div[2], 10).ToString() + ")");
                SetLabel12(dataGridView2.Rows[index].Cells[5].Value.ToString() + " " + CHART_UB_PRICE[1, 1, index, TIMENUM - 1].ToString() + " (" + Math.Round(best_bid_div[2], 10).ToString() + ")");
            }
        }
        private void Chart10(int index, double[] best_ask_div, double[] best_bid_div)
        {
            if (this.chart10.InvokeRequired)
            {
                CharDivtCallback d = new CharDivtCallback(Chart10);
                this.Invoke(d, new object[] { index, best_ask_div, best_bid_div });
            }
            else
            {
                int i = 0;
                double[] val = new double[4];
                chart10.Series[0].Points.Clear();
                chart10.Series[1].Points.Clear();
                chart10.Series[2].Points.Clear();
                chart10.Series[3].Points.Clear();
                double chart_center = (CHART_UB_PRICE[0, 0, index, TIMENUM - 1] + CHART_UB_PRICE[0, 1, index, TIMENUM - 1]) / 2;
                chart10.ChartAreas[0].AxisY.Maximum = chart_center * 1.05;
                chart10.ChartAreas[0].AxisY.Minimum = chart_center * 0.95;
                chart10.ChartAreas[0].AxisY.MajorGrid.Interval = chart_center * 0.01;
                if (chart_center > 0)
                {
                    for (i = 0; i < TIMENUM; i++)
                    {
                        chart10.Series[0].Points.AddXY(i, CHART_UB_PRICE[0, 0, index, i]);
                        chart10.Series[1].Points.AddXY(i, CHART_UB_PRICE[0, 1, index, i]);
                        chart10.Series[2].Points.AddXY(i, i * best_ask_div[0] + best_ask_div[1]);
                        chart10.Series[3].Points.AddXY(i, i * best_bid_div[0] + best_bid_div[1]);
                    }
                }
                SetLabel19(CHART_UB_PRICE[0, 0, index, TIMENUM - 1].ToString() + " (" + Math.Round(best_ask_div[2], 10).ToString() + ")");
                SetLabel20(CHART_UB_PRICE[0, 1, index, TIMENUM - 1].ToString() + " (" + Math.Round(best_bid_div[2], 10).ToString() + ")");
            }
        }

        // CLASS
        class XCoinAPI
        {
            private string m_sAPI_URL = "https://api.bithumb.com";
            private string m_sAPI_Key = "";
            private string m_sAPI_Secret = "";
            public XCoinAPI(string sAPI_Key, string sAPI_Secret)
            {
                this.m_sAPI_Key = sAPI_Key;
                this.m_sAPI_Secret = sAPI_Secret;
            }

            private string ByteToString(byte[] rgbyBuff)
            {
                string sHexStr = "";
                for (int nCnt = 0; nCnt < rgbyBuff.Length; nCnt++)
                {
                    sHexStr += rgbyBuff[nCnt].ToString("x2"); // Hex format
                }
                return (sHexStr);
            }

            private byte[] StringToByte(string sStr)
            {
                byte[] rgbyBuff = Encoding.UTF8.GetBytes(sStr);
                return (rgbyBuff);
            }

            private long MicroSecTime()
            {
                long nEpochTicks = 0;
                long nUnixTimeStamp = 0;
                long nNowTicks = 0;
                long nowMiliseconds = 0;
                string sNonce = "";
                DateTime DateTimeNow;
                nEpochTicks = new DateTime(1970, 1, 1).Ticks;
                DateTimeNow = DateTime.UtcNow;
                nNowTicks = DateTimeNow.Ticks;
                nowMiliseconds = DateTimeNow.Millisecond;
                nUnixTimeStamp = ((nNowTicks - nEpochTicks) / TimeSpan.TicksPerSecond);
                sNonce = nUnixTimeStamp.ToString() + nowMiliseconds.ToString("D03");
                return (Convert.ToInt64(sNonce));
            }

            private string Hash_HMAC(string sKey, string sData)
            {
                byte[] rgbyKey = Encoding.UTF8.GetBytes(sKey);
                using (var hmacsha512 = new HMACSHA512(rgbyKey))
                {
                    hmacsha512.ComputeHash(Encoding.UTF8.GetBytes(sData));
                    return (ByteToString(hmacsha512.Hash));
                }
            }

            public JObject xcoinApiCall(string sEndPoint, string sParams, ref string sRespBodyData)
            {
                string sAPI_Sign = "";
                string sPostData = sParams;
                string sHMAC_Key = "";
                string sHMAC_Data = "";
                string sResult = "";
                long nNonce = 0;
                HttpStatusCode nCode = 0;
                sPostData += "&endpoint=" + Uri.EscapeDataString(sEndPoint);
                try
                {
                    HttpWebRequest Request = (HttpWebRequest)WebRequest.Create(this.m_sAPI_URL + sEndPoint);
                    if (sEndPoint.Contains("public"))
                    {
                        Request = (HttpWebRequest)WebRequest.Create(this.m_sAPI_URL + sEndPoint + sParams);
                    }
                    else
                    {
                        byte[] rgbyData = Encoding.ASCII.GetBytes(sPostData);
                        nNonce = MicroSecTime();
                        sHMAC_Key = this.m_sAPI_Secret;
                        sHMAC_Data = sEndPoint + (char)0 + sPostData + (char)0 + nNonce.ToString();
                        sResult = Hash_HMAC(sHMAC_Key, sHMAC_Data);
                        sAPI_Sign = Convert.ToBase64String(StringToByte(sResult));
                        Request.Headers.Add("Api-Key", this.m_sAPI_Key);
                        Request.Headers.Add("Api-Sign", sAPI_Sign);
                        Request.Headers.Add("Api-Nonce", nNonce.ToString());
                        Request.Method = "POST";
                        Request.ContentType = "application/x-www-form-urlencoded";
                        Request.ContentLength = rgbyData.Length;
                        using (var stream = Request.GetRequestStream())
                        {
                            stream.Write(rgbyData, 0, rgbyData.Length);
                        }
                    }

                    var Response = (HttpWebResponse)Request.GetResponse();
                    sRespBodyData = new StreamReader(Response.GetResponseStream()).ReadToEnd();
                    return (JObject.Parse(sRespBodyData));
                }
                catch (WebException webEx)
                {
                    using (HttpWebResponse Response = (HttpWebResponse)webEx.Response)
                    {
                        nCode = Response.StatusCode;

                        using (StreamReader reader = new StreamReader(Response.GetResponseStream()))
                        {
                            sRespBodyData = reader.ReadToEnd();

                            return (JObject.Parse(sRespBodyData));
                        }
                    }
                }
            }
        }



        // 개발자전용버튼
        private void button3_Click(object sender, EventArgs e)
        {
            

            if (!SIM)
            {
                int i = 0;
                String FileName = "bithumb(bb).txt";
                if (File.Exists(FileName)) File.Delete(FileName);
                String line = null;
                StreamReader sr = new StreamReader(FileName, Encoding.Default);
                while ((line = sr.ReadLine()) != null)
                {
                    if (line.Contains("	"))
                    {
                        string market = line.Substring(0, line.IndexOf("	"));
                        line = TEXT_CUT(line, "	");
                        string addr = line;
                        for (i = 0; i < dataGridView1.Rows.Count; i++)
                        {
                            if (dataGridView1.Rows[i].Cells[0].Value.ToString() == market)
                                FILEWRITE("BITHUMB_BB.txt", market + "	" + BITHUMB_TRANS_FEE[i] + "	" + addr);
                        }
                    }
                }
                sr.Close();
                SetText11("\r\n");

                FileName = "binance(bb).txt";
                if (File.Exists(FileName)) File.Delete(FileName);
                line = null;
                sr = new StreamReader(FileName, Encoding.Default);
                while ((line = sr.ReadLine()) != null)
                {
                    if (line.Contains("	"))
                    {
                        string market = line.Substring(0, line.IndexOf("	"));
                        line = TEXT_CUT(line, "	");
                        string addr = line;
                        for (i = 0; i < dataGridView1.Rows.Count; i++)
                        {
                            if (dataGridView1.Rows[i].Cells[5].Value.ToString() == market)
                                FILEWRITE("BINANCE_BB.txt", market + "	" + BINANCE_BB_TRANS_FEE[i] + "	" + addr);
                        }
                    }
                }
                sr.Close();
                SetText11("\r\n");

                FileName = "upbit(ub).txt";
                if (File.Exists(FileName)) File.Delete(FileName);
                line = null;
                sr = new StreamReader(FileName, Encoding.Default);
                while ((line = sr.ReadLine()) != null)
                {
                    if (line.Contains("	"))
                    {
                        string market = line.Substring(0, line.IndexOf("	"));
                        line = TEXT_CUT(line, "	");
                        string addr = line;
                        for (i = 0; i < dataGridView2.Rows.Count; i++)
                        {
                            if (dataGridView2.Rows[i].Cells[0].Value.ToString() == market)
                                FILEWRITE("UPBIT_UB.txt", market + "	" + UPBIT_TRANS_FEE[i] + "	" + addr);
                        }
                    }
                }
                sr.Close();
                SetText11("\r\n");

                FileName = "binance(ub).txt";
                if (File.Exists(FileName)) File.Delete(FileName);
                line = null;
                sr = new StreamReader(FileName, Encoding.Default);
                while ((line = sr.ReadLine()) != null)
                {
                    if (line.Contains("	"))
                    {
                        string market = line.Substring(0, line.IndexOf("	"));
                        line = TEXT_CUT(line, "	");
                        string addr = line;
                        for (i = 0; i < dataGridView2.Rows.Count; i++)
                        {
                            if (dataGridView2.Rows[i].Cells[5].Value.ToString() == market)
                                FILEWRITE("BINANCE_UB.txt", market + "	" + BINANCE_UB_TRANS_FEE[i] + "	" + addr);
                        }
                    }
                }
                sr.Close();
                SetText11("\r\n");
            }
            else SetText1("개발자전용입니다.\r\n");
        }

    }
}
                           