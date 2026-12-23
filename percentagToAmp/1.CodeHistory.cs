using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HkCamer
{
    //============================================================================
    //Date          Author      Version             Item
    //2025/10/14    WC                              1.Add 滑鼠移動關閉上報 S6F1 功能，滑鼠停止60秒後開始恢復上報
    //                                              2.Modidy OverlayWindow 擋主螢幕中間即可  
    //2025/10/27    WC                              1.Issue 修正清除資料，未選擇第一項的問題
    //2025/11/03    WC                              1.Add 派送前將載入資料重置，避免人員使用到上次紀錄的
    //              WC                              2.Add 移除 screenshot 內資料夾，只保留30天
    //              WC                              3.Add 飛靶編號、左掛架、右掛架提供 User 輸入，避免 User 還要再重新手動輸入
    //2025/11/04    WC          1.1.1.32            1.Issue 修正輸入數量後太快執行，導致設定電流為0問題  
    //2025/12/09    WC          1.1.1.33            1.新增自動進出站功能
    //2025/12/29    WC          1.1.1.34            1.由 S6F11 移至 S10F3 才結束 Move Out 忙碌狀態
    //2026/05/07    WC          1.1.1.35            1.讀取 PLC 位置，抓取數值上報至S6F1
    //              WC                              2.修正機台狀態只可加入一次
    //2026/05/11    WC          1.1.1.36            1.修改滑鼠停止30秒後開始恢復上報，並立即上報一次S6F1
    //2026/06/23    WC          1.1.1.37            1.ReadDWithScale 只保留小數點兩位
    //              WC                              2.Add 防呆，以防還在運行中，觸發S6F1
    //2026/07/09    WC          1.1.1.38            1.PLC 連線中斷時，可自動重新連線
    //2026/07/22    WC          1.1.1.39            1.設定失敗(抓取太快，延遲1.5秒)
    //2026/09/XX    WC          1.1.1.40            1.大改版 通訊變更為 MQTT，功能只剩進出站與載入Recipe，其餘功能由PLC自行處理
    //2026/11/25    WC          2.0.0               1.完善 MQTT 轉換邏輯(補齊終端訊息與失敗彈窗、主畫面即時Logs、PPSelect與S6F1互斥防呆、警報全數解除通知、進出站30秒逾時自動解鎖)並於視窗顯示 x.y.z 版本號
    //2026/11/25    WC          2.0.1               1.MQTT ProcessDataReport 改為拆解 DataGridView JSON 成 29 個中文製程參數加上用水量(共30項)上報給新版 EAP
    //2026/11/26    WC          2.0.2               1.新增 EAP 模擬測試分頁(由 config.json EnableSimulation 控制防誤觸)與 ProcessDataReport 附加 RAWDATA 供新版 EAP 轉發 T1 看板
    //2026/11/27    WC          2.0.3               1.發送機台狀態給 EAP (StatusChangeReport / ReplyStatusReq) 改為轉換成 status_light_map 燈號狀態碼 (RUN->0, ALARM->1, IDLE->3, DOWN->10)
    //2026/12/10    WC          2.0.4               1.修復 S6F1_Timer 與 isStopTimer 狀態機死鎖並補齊併發與關機保護；修正 Alarm 發生與解除即時觸發 StatusChangeReport
    //2026/12/22    WC          2.0.5               1.新增警報 WarningList 與 # 代碼過濾並外移至 config.json；強化 PP_SELECT 防阻塞回覆、TransactionID 去重、遮罩恢復與每日背景清理截圖
    //2026/12/23    WC          2.0.6               1.改用 Dll\CyntecMqttLib 取代舊版 CyntecMqttClient.NET8.dll，所有發送 MQTT 封包自動封裝標準 MessageEnvelope（含 MessageId）
}
