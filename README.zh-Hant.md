# Lirin's Workshop

其他語言：[English](README.md)、[Polski](README.pl.md)、[Français](README.fr.md)

Lirin's Workshop 是為全盲玩家設計的小型 Windows 程式。它會列出 Lirin111 在 GitHub 上發布的所有無障礙模組、找出你的遊戲，並且只要按一個鍵就能安裝、更新與移除模組。它可以完全用鍵盤操作，並支援 NVDA、JAWS 與朗讀程式。

Lirin's Workshop 與遊戲開發商沒有任何關係。

## 下載

請在這裡下載安裝程式：https://github.com/Lirin111/LirinsWorkshop/releases/latest/download/LirinsWorkshopSetup.exe

這個連結永遠指向最新版本。發布頁面列出每個安裝程式的 sha256 校驗碼：https://github.com/Lirin111/LirinsWorkshop/releases

## 安裝 Lirin's Workshop

1. 執行 LirinsWorkshopSetup.exe。不需要系統管理員權限。
2. 選擇安裝程式的語言，然後按 Enter。
3. 安裝程式會建議一個位於你使用者設定檔中的資料夾。按 Enter 接受。
4. 如果需要桌面捷徑，請用空白鍵勾選「建立桌面捷徑」，然後按 Enter 開始安裝。
5. 最後一頁已勾選「啟動 Lirin's Workshop」。按 Enter 完成。

Lirin's Workshop 會出現在開始功能表，以及 Windows 設定的「應用程式」中。它會自動保持最新：有新版本時會詢問你，然後下載、檢查、安裝並重新啟動。

### 當 Windows 對安裝程式提出警告

安裝程式沒有使用付費憑證簽署，因此第一次執行時，Windows SmartScreen 可能會顯示「Windows 已保護您的電腦」。若要繼續：

1. 按 Tab 移到「其他資訊」連結，然後按 Enter。
2. 畫面會出現「仍要執行」按鈕。按 Tab 移到該按鈕，然後按 Enter。

如果瀏覽器表示這個檔案「不常被下載」，請開啟瀏覽器的下載清單，開啟該檔案的選單（在 Edge 中是檔案旁的「更多動作」按鈕），選擇「保留」，再按「仍要保留」確認。

請不要為此關閉 SmartScreen 或防毒軟體。你可以將檔案的 sha256 校驗碼與發布說明中的值比對，確認檔案是正版；在 PowerShell 中執行：Get-FileHash LirinsWorkshopSetup.exe

## 使用 Lirin's Workshop

視窗中依序有：顯示（篩選）、搜尋、模組清單、詳細資料、所選模組的按鈕、全部更新、檢查更新、設定、說明，以及狀態欄。

清單包含「模組」、「狀態」、「已安裝版本」、「最新版本」與「遊戲」欄位。狀態一律以文字表示，例如「有可用的更新」、「已安裝」、「未安裝，已找到遊戲」、「找不到遊戲」、「新」或「需手動安裝」。

若要安裝模組，請選取它並按 Enter。Lirin's Workshop 會下載模組、檢查下載的檔案、備份每個會被取代的遊戲檔案、在模組需要時安裝 MelonLoader 等模組載入器，並檢查結果。只要有任何步驟失敗，所有變更都會復原。解除安裝會讓遊戲資料夾恢復原狀；你在安裝後修改過的檔案會被保留。

每次啟動時，Lirin's Workshop 都會檢查自己的新版本、你的模組更新，以及新推出的模組。你會聽到一段簡短的摘要，例如「2 個模組更新，1 個新模組：Example Access。」

## 按鍵

- Tab 與 Shift+Tab：在各控制項之間移動。
- 上、下方向鍵、Home、End、Page Up、Page Down，或輸入名稱的開頭字母：在清單中移動。
- 在清單中按 Enter：安裝或更新所選模組。
- 在清單中按 Delete：解除安裝所選模組，會先詢問。
- 應用程式鍵或 Shift+F10：開啟所選模組的所有動作選單。
- F5：重新檢查遊戲、模組與更新。
- Ctrl+F：移到搜尋欄。
- Ctrl+U：更新所有有可用更新的模組。
- Ctrl+L：移到清單。
- Ctrl+逗號：設定。
- F1：說明。
- Esc：清除搜尋，或關閉對話方塊。
- Alt+F4：關閉 Lirin's Workshop。
- 每個按鈕和標籤也都有自己的 Alt 快速鍵字母，螢幕閱讀器會讀出來。

## 支援的遊戲與模組

- Broken Sword - Shadow of the Templars: Reforged：Broken Sword Reforged Access（Steam、GOG）
- Gibbous - A Cthulhu Adventure：Gibbous Access（Steam、GOG）
- The Secret of Monkey Island: Special Edition：Monkey Island Access（Steam、GOG）
- Overclocked: A History of Violence：Overclocked Access（Steam、GOG）
- The Longest Journey：The Longest Journey Access（Steam、GOG）。會開啟它自己的安裝視窗。
- The Witcher: Enhanced Edition：Witcher Access（Steam、GOG）。Windows 會要求系統管理員權限。
- Jitsu Squad：Jitsu Squad Accessibility（Steam）。會開啟它自己的安裝視窗。
- MARVEL Cosmic Invasion：MARVEL Cosmic Invasion Accessibility（Steam）。會開啟它自己的安裝視窗。
- Teenage Mutant Ninja Turtles: Shredder's Revenge：TMNT: Shredder's Revenge Accessibility（Steam）。會開啟它自己的安裝視窗。
- The Drifter：The Drifter Accessibility Mod（Steam、GOG）
- Vampire Crawlers：Vampire Crawlers Accessibility（Steam）
- Hand of Fate：Hand of Fate Accessibility（Steam）
- Hand of Fate 2：Hand of Fate 2 Accessibility（Steam、GOG）
- Silence：Silence Access（Steam）
- A Space for the Unbound：A Space for the Unbound Accessibility（Steam、GOG）
- Loco Motive：Loco Motive Accessibility（Steam、GOG）
- Slots and Daggers：Slots and Daggers Access（Steam）
- Hades II：Hades II Blind Accessibility（Steam、Epic），從 Thunderstore 安裝，並一併安裝 Hell2Modding

Lirin111 發布的新模組會自動出現在清單中，不需要新版本的 Lirin's Workshop。

## 問題與解決方法

- 找不到遊戲：選取模組並使用「選擇遊戲資料夾」，選擇遊戲所在的資料夾。
- 「遊戲正在更新」：Steam 正在下載遊戲。請等它完成後按 F5。
- 「遊戲更新後已失效」：遊戲更新後停用了模組。請重新安裝模組。
- 「不支援此遊戲版本」：模組只適用於特定版本的遊戲。請等待模組更新。
- Windows 要求權限：遊戲資料夾受到保護，或模組的安裝程式需要系統管理員權限。Lirin's Workshop 本身絕不會以系統管理員身分執行。
- 遊戲中沒有語音：請在啟動遊戲前先啟動螢幕閱讀器。
- 使用 MelonLoader 的遊戲第一次啟動會比較久且沒有聲音，這是正常的。
- 沒有網路：會顯示上次檢查的清單。
- 其他問題：開啟「設定」，選擇「開啟記錄資料夾」，並在 https://github.com/Lirin111/LirinsWorkshop/issues 回報時附上最新的記錄檔。

## 隱私

Lirin's Workshop 只會從 GitHub（Lirin111 的存放庫與 MelonLoader）和 Thunderstore 下載檔案。它不會傳送任何個人資料，也沒有遙測功能。

## 致謝與授權

Lirin's Workshop 與各模組由 Lirin111 製作。語音功能使用 Davy Kager 的 Tolk、NV Access 的 NVDA Controller Client 以及 System Access API。安裝程式以 Jordan Russell 與 Martijn Laan 的 Inno Setup 製作。模組可能使用 LavaGang 的 MelonLoader，《黑帝斯 II》的模組則使用 Hell2Modding 與 SGG_Modding 套件。完整清單與授權條款請見 THIRD-PARTY-NOTICES.txt。
