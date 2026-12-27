using System.Globalization;

namespace Rewind;

/// <summary>
/// Interface strings in the same 16 languages the game ships with. Each entry stores one
/// variant per language, separated by <c>|</c>; the order is <see cref="Languages"/>.
/// Every entry carries English, Simplified Chinese and Traditional Chinese at least; entries
/// added after 2.0.0 may stop there. The other languages fall back to English, and Traditional
/// Chinese falls back to Simplified Chinese rather than to English.
/// </summary>
public static class Strings
{
    public static readonly string[] Languages =
    {
        "en", "zh", "zh-TW", "ja", "ko", "fr", "de", "it", "pl", "pt", "ru", "es", "sv", "tr", "th", "ar",
    };

    // The game's settings.lua counts languages from 1.
    static readonly string[] GameIndex =
    {
        "en", "en", "zh", "fr", "de", "it", "pl", "pt",
        "ru", "es", "ja", "ko", "zh-TW", "es-MX", "sv", "th", "tr", "ar",
    };

    static readonly Dictionary<string, string> QuitName = new(StringComparer.Ordinal);
    static readonly Dictionary<string, string> Text = new(StringComparer.Ordinal);

    static Strings()
    {
        QuitName["en"] = "SAVE and QUIT";
        QuitName["zh"] = "保存并退出";
        QuitName["zh-TW"] = "儲存並離開";
        QuitName["ja"] = "セーブして終了";
        QuitName["ko"] = "저장하고 종료";
        QuitName["fr"] = "SAUVEGARDER ET QUITTER";
        QuitName["de"] = "SPEICHERN und BEENDEN";
        QuitName["it"] = "SALVA ed ESCI";
        QuitName["pl"] = "ZAPISZ I WYJDŹ";
        QuitName["pt"] = "SALVAR e SAIR";
        QuitName["ru"] = "СОХРАНИТЬ и ВЫЙТИ";
        QuitName["es"] = "GUARDAR Y SALIR";
        QuitName["sv"] = "SPARA OCH AVSLUTA";
        QuitName["tr"] = "KAYDET ve ÇIK";
        QuitName["th"] = "บันทึกและออก";
        QuitName["ar"] = "الحفظ والخروج";

        Add("history", "Rewind|回溯|回溯|Rewind|Rewind|Rewind|Rewind|Rewind|Rewind|Rewind|Rewind|Rewind|Rewind|Rewind|Rewind|Rewind");
        Add("this_run", "This run|这一局|這一局|このラン|이번 런|Cette partie|Dieser Lauf|Questa partita|Ta rozgrywka|Esta partida|Эта попытка|Esta partida|Den här omgången|Bu oyun|รอบนี้|هذه المحاولة");
        Add("earlier_run", "Earlier runs|更早的一局|更早的一局|前のラン|이전 런|Parties précédentes|Frühere Läufe|Partite precedenti|Poprzednie rozgrywki|Partidas anteriores|Прежние попытки|Partidas anteriores|Tidigare omgångar|Önceki oyunlar|รอบก่อน|محاولات سابقة");
        Add("mark_undo", "Can undo|可撤销|可撤銷|取り消せる|되돌릴 수 있음|Annulable|Rückgängig|Annullabile|Do cofnięcia|Pode desfazer|Можно отменить|Se puede deshacer|Kan ångras|Geri alınabilir|ย้อนได้|يمكن التراجع");
        Add("mark_noundo", "No undo|没有可撤销的一步|沒有可撤銷的一步|取り消し不可|되돌릴 수 없음|Pas d'annulation|Kein Rückgängig|Nessun annullo|Bez cofania|Sem desfazer|Без отмены|Sin deshacer|Ingen ångring|Geri alma yok|ย้อนไม่ได้|لا تراجع");
        Add("mark_pod", "Pod {0},{1}|舱体 {0},{1}|艙體 {0},{1}|ポッド {0},{1}|포드 {0},{1}|Cosse {0},{1}|Pod {0},{1}|Capsula {0},{1}|Pojemnik {0},{1}|Cápsula {0},{1}|Контейнер {0},{1}|Cápsula {0},{1}|Pod {0},{1}|Pod {0},{1}|พ็อด {0},{1}|الكبسولة {0},{1}");
        Add("mark_at", "At {0},{1}|在 {0},{1}|在 {0},{1}|{0},{1} にいる|{0},{1}에 있음|En {0},{1}|Bei {0},{1}|In {0},{1}|Na {0},{1}|Em {0},{1}|На {0},{1}|En {0},{1}|Vid {0},{1}|{0},{1}|ที่ {0},{1}|عند {0},{1}");
        Add("mark_spawn", "Spawn {0},{1}|出生 {0},{1}|出生 {0},{1}|出現 {0},{1}|출현 {0},{1}|Apparition {0},{1}|Spawn {0},{1}|Comparsa {0},{1}|Wejście {0},{1}|Aparição {0},{1}|Появление {0},{1}|Aparición {0},{1}|Uppkomst {0},{1}|Belirme {0},{1}|เกิด {0},{1}|ظهور {0},{1}");
        Add("pin", "Keep|保留|保留|残す|남기기|Garder|Behalten|Tieni|Zachowaj|Manter|Оставить|Conservar|Behåll|Sakla|เก็บไว้|إبقاء");
        Add("unpin", "Unpin|取消保留|取消保留|保持を解除|고정 해제|Relâcher|Freigeben|Rilascia|Zwolnij|Liberar|Снять|Soltar|Släpp|Bırak|ปล่อย|إفراج");
        Add("back", "Return here|回到这里|回到這裡|ここに戻る|여기로|Revenir ici|Hierhin|Torna qui|Wróć tu|Voltar aqui|Сюда|Volver aquí|Hit|Buraya|กลับที่นี่|إلى هنا");
        Add("back_hold", "This fight isn't on disk, so returning won't keep it. Return anyway?|正在打的这盘不在磁盘上，回去不会留下它。仍要回去？|正在打的這盤不在磁碟上，回去不會留下它。仍要回去？|今の戦闘はディスクにないので残りません。それでも戻りますか？|지금 전투는 디스크에 없어 남지 않습니다. 그래도 돌아갈까요?|Ce combat n'est pas sur le disque, il ne sera pas gardé. Revenir quand même ?|Dieser Kampf liegt nicht auf der Festplatte und bleibt nicht. Trotzdem zurück?|Questa battaglia non è su disco e non resta. Tornare lo stesso?|Ta walka nie jest na dysku i nie zostanie zachowana. Wrócić mimo to?|Esta luta não está no disco e não será mantida. Voltar mesmo assim?|Этот бой не на диске и не сохранится. Всё равно вернуться?|Este combate no está en el disco y no se conservará. ¿Volver igualmente?|Den här striden finns inte på disk och behålls inte. Gå tillbaka ändå?|Bu savaş diskte değil, dönünce kalmaz. Yine de dönülsün mü?|การต่อสู้นี้ไม่อยู่บนดิสก์ กลับไปแล้วจะไม่เหลือ ยังจะกลับไหม|هذه المعركة ليست على القرص ولن تُحفظ. العودة رغم ذلك؟");
        Add("back_q", "Your save on disk is backed up first. The board, the turn and the profile go back; later drops and reinforcements are rolled again.|磁盘上的进度会先备份。棋盘、回合和档案统计回到当时；之后的掉落和增援重新生成。|磁碟上的進度會先備份。棋盤、回合和檔案統計回到當時；之後的掉落和增援重新生成。|ディスク上の進行を先に控えます。盤面・ターン・記録は当時に戻り、その後のドロップと増援は引き直されます。|디스크의 진행을 먼저 백업합니다. 전장, 턴, 기록은 그때로 돌아가고 이후 보상과 증원은 다시 뽑힙니다.|La sauvegarde sur disque est d'abord copiée. Le plateau, le tour et le profil reviennent ; les butins et renforts suivants sont retirés.|Der Spielstand auf der Festplatte wird zuerst gesichert. Brett, Zug und Profil gehen zurück; spätere Beute und Verstärkung werden neu gezogen.|Il salvataggio su disco viene prima copiato. Tavola, turno e profilo tornano indietro; bottini e rinforzi successivi vengono ripescati.|Zapis na dysku jest najpierw kopiowany. Plansza, tura i profil wracają; późniejsze łupy i posiłki losują się od nowa.|O save no disco é copiado primeiro. O tabuleiro, o turno e o perfil voltam; itens e reforços seguintes são sorteados de novo.|Запись на диске сначала копируется. Поле, ход и профиль возвращаются; дальнейшая добыча и подкрепления выпадут заново.|La partida en disco se copia primero. El tablero, el turno y el perfil vuelven; los botines y refuerzos siguientes se sortean de nuevo.|Sparfilen på disk kopieras först. Brädet, omgången och profilen går tillbaka; senare fynd och förstärkningar slumpas om.|Diskteki kayıt önce yedeklenir. Tahta, tur ve profil geri gider; sonraki düşenler ve takviyeler yeniden çekilir.|เซฟบนดิสก์จะถูกสำรองก่อน กระดาน เทิร์น และโปรไฟล์จะย้อนกลับ ของดรอปและกำลังเสริมหลังจากนี้จะสุ่มใหม่|يُنسخ الحفظ على القرص أولًا. تعود الرقعة والجولة والسجل، وتُسحب الغنائم والتعزيزات التالية من جديد.");
        Add("delete", "Delete|删除|刪除|削除|삭제|Supprimer|Löschen|Elimina|Usuń|Excluir|Удалить|Eliminar|Ta bort|Sil|ลบ|حذف");
        Add("delete_q", "Only this point is removed. The game you are playing stays as it is.|只删掉这条记录，正在玩的进度不会变。|只刪掉這條紀錄，正在玩的進度不會變。|この地点だけを消します。プレイ中の進行はそのままです。|이 지점만 지웁니다. 플레이 중인 진행은 그대로입니다.|Seul ce point est supprimé. La partie en cours ne change pas.|Nur dieser Punkt wird gelöscht. Der laufende Spielstand bleibt.|Viene eliminato solo questo punto. La partita in corso resta com'è.|Usuwany jest tylko ten punkt. Trwająca gra się nie zmienia.|Só este ponto é excluído. O jogo em andamento não muda.|Удаляется только эта точка. Текущая игра не меняется.|Solo se elimina este punto. La partida en curso no cambia.|Bara den här punkten tas bort. Spelet du spelar ändras inte.|Yalnızca bu nokta silinir. Oynadığın oyun olduğu gibi kalır.|ลบเฉพาะจุดนี้ เกมที่กำลังเล่นอยู่ไม่เปลี่ยน|تُحذف هذه النقطة فقط. اللعبة الجارية تبقى كما هي.");
        Add("note", "Note|备注|備註|メモ|메모|Note|Notiz|Nota|Notatka|Nota|Заметка|Nota|Anteckning|Not|บันทึก|ملاحظة");
        Add("note_q", "A few words you'll recognize. Leave blank to clear.|写一句自己认得出来的话，留空就清掉。|寫一句自己認得出來的話，留空就清掉。|あとで分かる一言を。空欄にすると消えます。|나중에 알아볼 말을 적으세요. 비우면 지워집니다.|Quelques mots pour le reconnaître. Vide pour l'effacer.|Ein paar Worte, die du wiedererkennst. Leer lassen löscht sie.|Qualche parola per riconoscerlo. Vuoto per toglierla.|Kilka słów, które rozpoznasz. Puste pole ją usuwa.|Algumas palavras para reconhecer. Em branco apaga.|Пара слов, по которым узнаете. Пусто — удалит.|Unas palabras para reconocerlo. Vacío la borra.|Några ord du känner igen. Tomt tar bort den.|Tanıyacağın birkaç kelime. Boş bırakınca silinir.|ใส่คำที่ตัวเองจำได้ เว้นว่างเพื่อลบ|كلمات قليلة تتعرّف عليها. اتركه فارغًا للإزالة.");
        Add("ok", "OK|好|好|OK|확인|OK|OK|OK|OK|OK|ОК|OK|OK|Tamam|ตกลง|حسنًا");
        Add("cancel", "Cancel|取消|取消|キャンセル|취소|Annuler|Abbrechen|Annulla|Anuluj|Cancelar|Отмена|Cancelar|Avbryt|İptal|ยกเลิก|إلغاء");
        Add("confirm", "Confirm|确认|確認|確認|확인|Confirmer|Bestätigen|Conferma|Potwierdź|Confirmar|Подтвердить|Confirmar|Bekräfta|Onayla|ยืนยัน|تأكيد");
        Add("back_ask", "Return to this point?|回到这一步？|回到這一步？|この地点に戻りますか？|이 지점으로 돌아갈까요?|Revenir à ce point ?|Zu diesem Punkt zurück?|Tornare a questo punto?|Wrócić do tego punktu?|Voltar a este ponto?|Вернуться к этой точке?|¿Volver a este punto?|Gå tillbaka hit?|Bu noktaya dönülsün mü?|กลับมาจุดนี้ไหม|العودة إلى هذه النقطة؟");
        Add("delete_ask", "Delete this point?|删掉这一条？|刪掉這一條？|この地点を消しますか？|이 지점을 지울까요?|Supprimer ce point ?|Diesen Punkt löschen?|Eliminare questo punto?|Usunąć ten punkt?|Excluir este ponto?|Удалить эту точку?|¿Eliminar este punto?|Ta bort den här punkten?|Bu nokta silinsin mi?|ลบจุดนี้ไหม|حذف هذه النقطة؟");
        Add("previews", "Game previews|游戏画面预览|遊戲畫面預覽");
        Add("previews_on", "Capture on|已开启|已開啟");
        Add("previews_off", "Capture off|已关闭|已關閉");
        Add("close_warning", "Rewind will close the game. Unsaved moves will be lost.|回溯会关闭游戏，尚未保存的操作会丢失。|回溯會關閉遊戲，尚未儲存的操作會遺失。");
        Add("trash", "Trash|回收站|回收筒");
        Add("trash_hint", "Recover a step here or delete it permanently.|移入回收站的记录可恢复，只有手动彻底删除才会清除。|移入回收筒的紀錄可復原，只有手動永久刪除才會清除。");
        Add("trash_q", "Move this step to Trash? You can recover it later.|将记录移入回收站？之后可恢复。|將紀錄移入回收筒？之後可復原。");
        Add("recover", "Recover|恢复记录|復原紀錄");
        Add("purge", "Delete forever|彻底删除|永久刪除");
        Add("purge_q", "Permanently delete this point and its preview? This cannot be undone.|彻底删除记录和预览图？此操作无法撤销。|永久刪除紀錄和預覽圖？此操作無法復原。");
        Add("more", "Details|更多|更多");
        Add("details", "Step details|记录详情|紀錄詳情");
        Add("open_folder", "Open folder|打开目录|開啟目錄");
        Add("search", "Note, mission or date|备注、任务或日期|備註、任務或日期");
        Add("no_match", "No matching steps|没有匹配的记录|沒有符合的紀錄");
        Add("clear_filter", "Reset filters|清除筛选|清除篩選");
        Add("islands", "All islands|全部岛屿|全部島嶼");
        Add("pins", "Kept|已保留|已保留");
        Add("branch", "Path {0}|分支 {0}|分支 {0}");
        Add("parent", "From {0}|源自 {0}|來自 {0}");
        Add("current", "On disk|当前存档|目前存檔");
        Add("target", "Target|目标记录|目標紀錄");
        Add("manual_keep", "Manual|手动|手動");
        Add("normal", "Checked|检查正常|檢查正常");
        Add("unknown", "Unverified|未验证|未驗證");
        Add("damaged", "Damaged|已损坏|已損壞");
        Add("invalid", "This step failed integrity checks. Restore is disabled.|完整性检查未通过，已禁止写回。|完整性檢查未通過，已禁止寫回。");
        Add("rotation", "Previous save only. Keeps the current profile and clears the undo buffer.|仅找回了轮换前的主存档。写回时保留当前档案统计，并清除撤销缓冲。|僅找回了輪換前的主存檔。寫回時保留目前檔案統計，並清除復原緩衝。");
        Add("unknown_hint", "Unverified save or legacy backup. Continue only if you trust it.|存档格式未识别或旧备份缺少校验信息，仅在信任来源时继续。|存檔格式未識別或舊備份缺少校驗資訊，僅在信任來源時繼續。");
        Add("force", "Force quit|强制退出|強制結束");
        Add("force_hint", "The game is still open. Quit manually and retry, or force quit and risk losing unsaved moves.|游戏仍在运行。建议先手动退出再重试。强制退出可能丢失未保存的操作。|遊戲仍在執行。建議先手動結束再重試。強制結束可能遺失尚未儲存的操作。");
        Add("force_ok", "Force quit & restore|强制退出并写回|強制結束並寫回");
        Add("restore_hint", "Rewind backs up existing files before replacing them, then tries to start the game.|写回前会备份已有存档，完成后尝试启动游戏。|寫回前會備份現有存檔，完成後嘗試啟動遊戲。");
        Add("restored", "Save restored|存档已写回|存檔已寫回");
        Add("launched", "Launch requested. Choose Continue in game.|已请求启动游戏，请在游戏中选择继续。|已要求啟動遊戲，請在遊戲中選擇繼續。");
        Add("no_launch", "Start the game manually and choose Continue.|未自动启动游戏，请手动打开并选择继续。|未自動啟動遊戲，請手動開啟並選擇繼續。");
        Add("no_profile", "Select this profile manually in the game.|未能切换档案，请在游戏中手动选择此档案。|未能切換檔案，請在遊戲中手動選擇此檔案。");
        Add("backups", "Restore backups|回溯前备份|回溯前備份");
        Add("backup_hint", "Last {0} backups for this profile. Select one to compare and restore.|每个档案保留最近 {0} 份备份。选择一份可比较并恢复。|每個檔案保留最近 {0} 份備份。選擇一份可比較並復原。");
        Add("undo", "Undo restore|撤销回溯|復原回溯");
        Add("backup_ok", "Backup saved · {0}|已备份 · {0}|已備份 · {0}");
        Add("backup_none", "No previous files to back up.|此前没有可备份的文件。|此前沒有可備份的檔案。");
        Add("undo_na", "Backup has no usable save. Open the data folder to inspect it.|备份中没有可用的游戏存档，可打开数据目录检查文件。|備份中沒有可用的遊戲存檔，可開啟資料目錄檢查檔案。");
        Add("mech", "Mech HP|机甲耐久|機甲耐久");
        Add("power", "Grid|电网|電網");
        Add("round", "Turn|回合|回合");
        Add("island_name", "Island|岛屿|島嶼");
        Add("choose", "Choose…|选择…|選擇…");
        Add("paths", "Game & saves|游戏与存档|遊戲與存檔");
        Add("save_path", "Save folder|存档目录|存檔目錄");
        Add("record", "Recording & recovery|记录与恢复|紀錄與復原");
        Add("auto", "Auto capture|自动记录|自動紀錄");
        Add("off", "Off|关闭|關閉");
        Add("on", "On|开启|開啟");
        Add("paused", "Auto capture off|自动记录已关闭|自動紀錄已關閉");
        Add("retention", "Keep automatic steps|自动记录保留时间|自動紀錄保留時間");
        Add("forever", "Forever|长期保留|長期保留");
        Add("days", "{0} days|{0} 天|{0} 天");
        Add("policy", "Expired steps move to Trash. Manual, noted and pinned steps stay.|到期后移入回收站。手动、备注和锁定的记录长期保留。|到期後移入回收筒。手動、備註和鎖定的紀錄長期保留。");
        Add("advanced", "Advanced · optional mod|高级 · 可选模组|進階 · 選用模組");
        Add("about", "About & diagnostics|关于与诊断|關於與診斷");
        Add("empty_earlier", "Steps from other runs appear here when you start a new run.|开启新一局后，可以在这里查看之前的记录。|開始新的一局後，可以在這裡檢視之前的紀錄。");
        Add("empty_auto", "Play until the game saves to disk, or keep a disk save manually.|等游戏写入存档后会自动记录，也可以手动记录当前存档。|等遊戲寫入存檔後會自動紀錄，也可以手動記錄目前存檔。");
        Add("empty_paused", "Auto capture is off. Keep a disk save manually or enable recording in Settings.|自动记录已关闭。可手动记录当前存档，或在设置中开启自动记录。|自動紀錄已關閉。可手動記錄目前存檔，或在設定中開啟自動紀錄。");
        Add("disk_error", "Cannot read the current save. Check file permissions and integrity.|无法读取当前存档，请检查权限和文件完整性。|無法讀取目前存檔，請檢查權限和檔案完整性。");
        Add("choose_game", "Choose game folder|选择游戏目录|選擇遊戲目錄");
        Add("choose_save", "Choose save folder|选择存档目录|選擇存檔目錄");
        Add("unsaved_step", "Disk save not in history|当前存档尚未记录|目前存檔尚未記錄");
        Add("lock_step", "Pin|锁定|鎖定");
        Add("unlock_step", "Unpin|解锁|解鎖");
        Add("empty_backup", "This backup has no active run. Restoring it will remove the current run from disk.|这份备份没有进行中的对局。恢复后将移除磁盘上的当前对局。|這份備份沒有進行中的對局。復原後將移除磁碟上的目前對局。");
        Add("folder_hint", "Folder changes apply immediately.|选择目录后立即生效。|選擇目錄後立即生效。");
        Add("no_run", "No active run|没有进行中的对局|沒有進行中的對局");
        Add("no_run_result", "The profile was restored without an active run.|已恢复档案，当前没有进行中的对局。|已復原檔案，目前沒有進行中的對局。");
        Add("capture", "Keep disk save|记录当前存档|記錄目前存檔");
        Add("sync_error", "Sync failed · check log|同步失败，请查看日志|同步失敗，請查看日誌");
        Add("empty_title", "No steps to return to yet|还没有可以回去的步骤|還沒有可以回去的步驟|戻れる地点はまだありません|돌아갈 지점이 아직 없습니다|Aucun point de retour|Noch keine Rückkehrpunkte|Nessun punto di ritorno|Nie ma punktów powrotu|Ainda sem pontos de retorno|Точек возврата пока нет|Aún no hay puntos de retorno|Inga punkter att gå tillbaka till|Henüz dönülecek nokta yok|ยังไม่มีจุดให้กลับไป|لا توجد نقاط للعودة بعد");
        Add("empty_other", "Nothing here for now|这里暂时是空的|這裡暫時是空的|ここは今のところ空です|지금은 비어 있습니다|Rien ici pour l'instant|Hier ist vorerst nichts|Per ora è vuoto|Na razie pusto|Nada aqui por enquanto|Пока здесь пусто|Aquí no hay nada por ahora|Inget här ännu|Şimdilik boş|ตอนนี้ยังว่างอยู่|لا شيء هنا الآن");
        Add("keys_hint", "↑↓ select · Enter returns here|↑↓ 选择 · 回车回到这里|↑↓ 選擇 · Enter 回到這裡|↑↓ 選択 · Enter でここに戻る|↑↓ 선택 · Enter 로 여기로|↑↓ choisir · Entrée revient ici|↑↓ wählen · Enter kehrt hierher zurück|↑↓ scegli · Invio torna qui|↑↓ wybór · Enter wraca tutaj|↑↓ escolher · Enter volta aqui|↑↓ выбор · Enter — вернуться сюда|↑↓ elegir · Enter vuelve aquí|↑↓ välj · Enter går hit|↑↓ seç · Enter buraya döner|↑↓ เลือก · Enter กลับมาที่นี่|↑↓ اختيار · Enter للعودة إلى هنا");
        Add("appearance", "Appearance|外观|外觀|表示|모양|Apparence|Darstellung|Aspetto|Wygląd|Aparência|Вид|Aspecto|Utseende|Görünüm|รูปลักษณ์|المظهر");
        Add("data", "Data|数据|資料|データ|데이터|Données|Daten|Dati|Dane|Dados|Данные|Datos|Data|Veriler|ข้อมูล|البيانات");
        Add("done", "Done|完成|完成|完了|완료|Terminé|Fertig|Fatto|Gotowe|Concluir|Готово|Listo|Klar|Bitti|เสร็จ|تم");
        Add("settings", "Settings|设置|設定|設定|설정|Réglages|Einstellungen|Impostazioni|Ustawienia|Ajustes|Настройки|Ajustes|Inställningar|Ayarlar|ตั้งค่า|الإعدادات");
        Add("opacity", "Opacity|透明度|透明度|濃さ|농도|Opacité|Deckkraft|Opacità|Krycie|Opacidade|Прозрачность|Opacidad|Täthet|Yoğunluk|ความทึบ|العتامة");
        Add("theme", "Theme|主题|主題");
        Add("theme_light", "Light|浅色|淺色");
        Add("theme_dark", "Dark|深色|深色");
        Add("size", "Text size|字号|字級|文字サイズ|글자 크기|Taille du texte|Schriftgröße|Dimensione testo|Rozmiar tekstu|Tamanho do texto|Размер текста|Tamaño del texto|Textstorlek|Yazı boyutu|ขนาดตัวอักษร|حجم النص");
        Add("working", "Working…|正在处理…|正在處理…|処理中…|처리 중…|En cours…|Wird ausgeführt…|In corso…|Trwa…|Em andamento…|Выполняется…|En curso…|Arbetar…|İşleniyor…|กำลังดำเนินการ…|جارٍ العمل…");
        Add("open_game", "Open game|打开游戏|打開遊戲|ゲームを開く|게임 열기|Ouvrir le jeu|Spiel öffnen|Apri il gioco|Otwórz grę|Abrir o jogo|Открыть игру|Abrir el juego|Öppna spelet|Oyunu aç|เปิดเกม|فتح اللعبة");
        Add("today", "Today {0}|今天 {0}|今天 {0}|今日 {0}|오늘 {0}|Aujourd'hui {0}|Heute {0}|Oggi {0}|Dziś {0}|Hoje {0}|Сегодня {0}|Hoy {0}|I dag {0}|Bugün {0}|วันนี้ {0}|اليوم {0}");
        Add("yesterday", "Yesterday {0}|昨天 {0}|昨天 {0}|昨日 {0}|어제 {0}|Hier {0}|Gestern {0}|Ieri {0}|Wczoraj {0}|Ontem {0}|Вчера {0}|Ayer {0}|I går {0}|Dün {0}|เมื่อวาน {0}|أمس {0}");
        Add("island", "Island {0}|第 {0} 岛|第 {0} 島|島 {0}|섬 {0}|Île {0}|Insel {0}|Isola {0}|Wyspa {0}|Ilha {0}|Остров {0}|Isla {0}|Ö {0}|Ada {0}|เกาะ {0}|الجزيرة {0}");
        Add("grid", "Grid {0}/{1}|输电网 {0}/{1}|電力網 {0}/{1}|電力 {0}/{1}|전력망 {0}/{1}|Réseau {0}/{1}|Netz {0}/{1}|Rete {0}/{1}|Sieć {0}/{1}|Rede {0}/{1}|Сеть {0}/{1}|Red {0}/{1}|Nät {0}/{1}|Şebeke {0}/{1}|กริด {0}/{1}|الشبكة {0}/{1}");
        Add("turn_start", "Turn {0} begins|第 {0} 回合开始|第 {0} 回合開始|ターン {0} の開始|턴 {0} 시작|Début du tour {0}|Runde {0} beginnt|Inizio turno {0}|Początek tury {0}|Início do turno {0}|Начало хода {0}|Empieza el turno {0}|Omgång {0} börjar|Tur {0} başlıyor|เริ่มเทิร์น {0}|بداية الجولة {0}");
        Add("after_action", "Turn {0}, action {1}|第 {0} 回合，第 {1} 次行动后|第 {0} 回合，第 {1} 次行動後|ターン {0}、{1} 回目の行動後|턴 {0}, 행동 {1} 후|Tour {0}, action {1}|Runde {0}, Aktion {1}|Turno {0}, azione {1}|Tura {0}, ruch {1}|Turno {0}, ação {1}|Ход {0}, действие {1}|Turno {0}, acción {1}|Omgång {0}, drag {1}|Tur {0}, hamle {1}|เทิร์น {0} แอ็กชัน {1}|الجولة {0}، الإجراء {1}");
        Add("end_turn", "Turn {0}, enemy turn|第 {0} 回合，对方回合|第 {0} 回合，對方回合|ターン {0}、敵のターン|턴 {0}, 적 턴|Tour {0}, tour ennemi|Runde {0}, Gegnerzug|Turno {0}, turno nemico|Tura {0}, tura wroga|Turno {0}, turno inimigo|Ход {0}, ход врага|Turno {0}, turno enemigo|Omgång {0}, fiendens tur|Tur {0}, düşman turu|เทิร์น {0} เทิร์นศัตรู|الجولة {0}، جولة العدو");
        Add("deploy", "Deployment|部署|部署|配置|배치|Déploiement|Aufstellung|Schieramento|Rozmieszczenie|Posicionamento|Развёртывание|Despliegue|Utplacering|Konuşlanma|วางกำลัง|الانتشار");
        Add("region", "Choose a mission|选任务|選任務|任務を選ぶ|임무 선택|Choisir une mission|Mission wählen|Scegli una missione|Wybór misji|Escolher missão|Выбор задания|Elegir misión|Välj uppdrag|Görev seç|เลือกภารกิจ|اختيار مهمة");
        Add("map", "On the island|在岛上|在島上|島の上|섬에서|Sur l'île|Auf der Insel|Sull'isola|Na wyspie|Na ilha|На острове|En la isla|På ön|Adada|บนเกาะ|على الجزيرة");
        Add("shop", "Shop|商店|商店|ショップ|상점|Boutique|Laden|Negozio|Sklep|Loja|Магазин|Tienda|Butik|Dükkân|ร้านค้า|المتجر");
        Add("done_battle", "Battle over|战斗结束|戰鬥結束|戦闘終了|전투 종료|Combat terminé|Kampf vorbei|Battaglia finita|Walka skończona|Combate encerrado|Бой окончен|Combate terminado|Striden över|Savaş bitti|จบการต่อสู้|انتهت المعركة");
        Add("pick", "Choose an island|选岛|選島|島を選ぶ|섬 선택|Choisir une île|Insel wählen|Scegli un'isola|Wybór wyspy|Escolher ilha|Выбор острова|Elegir isla|Välj ö|Ada seç|เลือกเกาะ|اختيار جزيرة");
        Add("turn", "Turn {0}|第 {0} 回合|第 {0} 回合|ターン {0}|턴 {0}|Tour {0}|Runde {0}|Turno {0}|Tura {0}|Turno {0}|Ход {0}|Turno {0}|Omgång {0}|Tur {0}|เทิร์น {0}|الجولة {0}");
        Add("manual", "Saved|已保存|已儲存|保存した|저장됨|Enregistré|Gespeichert|Salvato|Zapisane|Salvo|Сохранено|Guardado|Sparat|Kaydedildi|บันทึกแล้ว|تم الحفظ");
        Add("saved", "You can return to this point|可以回到这一步了|可以回到這一步了|この地点に戻れます|이 지점으로 돌아갈 수 있습니다|Vous pouvez revenir à ce point|Du kannst zu diesem Punkt zurück|Puoi tornare a questo punto|Możesz tu wrócić|Você pode voltar a este ponto|Сюда можно вернуться|Puedes volver a este punto|Du kan återvända hit|Bu noktaya dönebilirsin|กลับมาจุดนี้ได้|يمكنك العودة إلى هذه النقطة");
        Add("same", "This point is already listed|这一步已经在列表里|這一步已經在列表裡|この地点はもう一覧にあります|이미 목록에 있습니다|Ce point est déjà dans la liste|Dieser Punkt steht schon in der Liste|Questo punto è già nell'elenco|Ten punkt jest już na liście|Este ponto já está na lista|Эта точка уже есть в списке|Este punto ya está en la lista|Den här punkten finns redan i listan|Bu nokta zaten listede|จุดนี้อยู่ในรายการแล้ว|هذه النقطة موجودة في القائمة");
        Add("returned", "Back at this point. The game is open again.|已回到这一步，游戏已经重新打开|已回到這一步，遊戲已經重新開啟|この地点に戻りました。ゲームも開き直しました|이 지점으로 돌아왔습니다. 게임도 다시 열렸습니다|Retour à ce point. Le jeu est rouvert.|Zurück an diesem Punkt. Das Spiel läuft wieder.|Tornato a questo punto. Il gioco è di nuovo aperto.|Wrócono do tego punktu. Gra znów działa.|De volta a este ponto. O jogo está aberto de novo.|Возврат к этому шагу. Игра снова открыта.|De vuelta en este punto. El juego está abierto otra vez.|Tillbaka vid den här punkten. Spelet är öppet igen.|Bu noktaya dönüldü. Oyun yeniden açıldı.|กลับมาที่จุดนี้แล้ว เกมเปิดขึ้นใหม่แล้ว|عُدت إلى هذه النقطة. اللعبة مفتوحة من جديد.");
        Add("empty", "Press Esc in the game and choose {0}. The step shows up here.|在游戏里按 Esc，选择{0}。这一步会出现在这里。|在遊戲裡按 Esc，選擇{0}。這一步會出現在這裡。|ゲームで Esc を押して{0}を選ぶと、ここに残ります。|게임에서 Esc를 누르고 {0}을(를) 선택하면 여기에 남습니다.|Appuyez sur Échap dans le jeu et choisissez {0}. L'étape apparaît ici.|Drücke im Spiel Esc und wähle {0}. Der Punkt erscheint hier.|Premi Esc nel gioco e scegli {0}. Il punto compare qui.|Naciśnij Esc w grze i wybierz {0}. Ten punkt pojawi się tutaj.|Pressione Esc no jogo e escolha {0}. O ponto aparece aqui.|Нажмите Esc в игре и выберите {0}. Точка появится здесь.|Pulsa Esc en el juego y elige {0}. El punto aparece aquí.|Tryck på Esc i spelet och välj {0}. Punkten dyker upp här.|Oyunda Esc'ye bas ve {0} seç. Nokta burada görünür.|กด Esc ในเกมแล้วเลือก {0} จุดนี้จะปรากฏที่นี่|اضغط Esc في اللعبة واختر {0}. ستظهر النقطة هنا.");
        Add("open_log", "Open log|打开日志|開啟日誌|ログを開く|로그 열기|Ouvrir le journal|Protokoll öffnen|Apri registro|Otwórz dziennik|Abrir registro|Открыть журнал|Abrir registro|Öppna loggen|Günlüğü aç|เปิดบันทึก|فتح السجل");
        Add("open_data", "Open folder|打开文件夹|開啟資料夾|フォルダーを開く|폴더 열기|Ouvrir le dossier|Ordner öffnen|Apri cartella|Otwórz folder|Abrir pasta|Открыть папку|Abrir carpeta|Öppna mappen|Klasörü aç|เปิดโฟลเดอร์|فتح المجلد");
        Add("error_title", "Something went wrong|出了点问题|出了點問題|問題が起きました|문제가 생겼습니다|Un problème est survenu|Etwas ist schiefgelaufen|Qualcosa è andato storto|Coś poszło nie tak|Algo deu errado|Что-то пошло не так|Algo salió mal|Något gick fel|Bir sorun oluştu|เกิดปัญหา|حدث خطأ");
        Add("error_generic", "The details are in the log.|详细原因已经写进日志。|詳細原因已經寫進日誌。|詳しい原因はログにあります。|자세한 원인은 로그에 있습니다.|Les détails sont dans le journal.|Einzelheiten stehen im Protokoll.|I dettagli sono nel registro.|Szczegóły są w dzienniku.|Os detalhes estão no registro.|Подробности — в журнале.|Los detalles están en el registro.|Detaljerna finns i loggen.|Ayrıntılar günlükte.|รายละเอียดอยู่ในบันทึก|التفاصيل في السجل.");
        Add("error_game_missing", "Into the Breach was not found. Choose the game folder with \"rewind --install --game PATH\".|找不到《Into the Breach》。用 “rewind --install --game 游戏目录” 指定位置。|找不到《Into the Breach》。用 “rewind --install --game 遊戲目錄” 指定位置。|『Into the Breach』が見つかりません。「rewind --install --game パス」で場所を指定してください。|『Into the Breach』를 찾지 못했습니다. 「rewind --install --game 경로」로 위치를 지정하세요.|Into the Breach est introuvable. Indiquez le dossier avec « rewind --install --game CHEMIN ».|Into the Breach wurde nicht gefunden. Ordner mit „rewind --install --game PFAD“ angeben.|Into the Breach non è stato trovato. Indica la cartella con \"rewind --install --game PERCORSO\".|Nie znaleziono Into the Breach. Wskaż folder przez \"rewind --install --game ŚCIEŻKA\".|Into the Breach não foi encontrado. Indique a pasta com \"rewind --install --game CAMINHO\".|Into the Breach не найдена. Укажите папку: rewind --install --game ПУТЬ.|No se encontró Into the Breach. Indica la carpeta con «rewind --install --game RUTA».|Into the Breach hittades inte. Ange mappen med \"rewind --install --game SÖKVÄG\".|Into the Breach bulunamadı. Klasörü \"rewind --install --game YOL\" ile belirtin.|ไม่พบ Into the Breach ระบุโฟลเดอร์ด้วย \"rewind --install --game พาธ\"|لم يتم العثور على Into the Breach. حدّد المجلد عبر \"rewind --install --game المسار\".");
        Add("error_game_running", "The game is still running. Close it and try again.|游戏还在运行。关掉它再试一次。|遊戲還在執行。關掉它再試一次。|ゲームがまだ動いています。終了してからもう一度お試しください。|게임이 아직 실행 중입니다. 종료한 뒤 다시 시도하세요.|Le jeu tourne encore. Fermez-le et réessayez.|Das Spiel läuft noch. Beenden Sie es und versuchen Sie es erneut.|Il gioco è ancora in esecuzione. Chiudilo e riprova.|Gra wciąż działa. Zamknij ją i spróbuj ponownie.|O jogo ainda está aberto. Feche-o e tente de novo.|Игра всё ещё запущена. Закройте её и попробуйте снова.|El juego sigue abierto. Ciérralo e inténtalo de nuevo.|Spelet körs fortfarande. Stäng det och försök igen.|Oyun hâlâ açık. Kapatıp tekrar dene.|เกมยังเปิดอยู่ ปิดแล้วลองอีกครั้ง|اللعبة ما زالت تعمل. أغلقها وحاول مجددًا.");
        Add("error_snapshot", "This point cannot be used. The saved files are incomplete.|这一步的记录不完整，没法使用。|這一步的紀錄不完整，無法使用。|この地点は使えません。保存ファイルが不完全です。|이 지점은 사용할 수 없습니다. 저장 파일이 불완전합니다.|Ce point est inutilisable. Les fichiers sont incomplets.|Dieser Punkt ist unbrauchbar. Die Dateien sind unvollständig.|Questo punto non è utilizzabile. I file sono incompleti.|Ten punkt jest nieużyteczny. Pliki są niekompletne.|Este ponto não pode ser usado. Os arquivos estão incompletos.|Эту точку нельзя использовать. Файлы неполные.|Este punto no se puede usar. Los archivos están incompletos.|Den här punkten går inte att använda. Filerna är ofullständiga.|Bu nokta kullanılamaz. Dosyalar eksik.|ใช้จุดนี้ไม่ได้ ไฟล์ไม่ครบ|لا يمكن استخدام هذه النقطة. الملفات غير مكتملة.");
        Add("error_start", "The game did not open. You can start it from Steam.|游戏没能打开。可以从 Steam 启动。|遊戲沒能開啟。可以從 Steam 啟動。|ゲームを開けませんでした。Steam から起動できます。|게임을 열지 못했습니다. Steam에서 실행할 수 있습니다.|Le jeu ne s'est pas lancé. Vous pouvez le démarrer depuis Steam.|Das Spiel wurde nicht geöffnet. Sie können es über Steam starten.|Il gioco non si è aperto. Puoi avviarlo da Steam.|Gra się nie otworzyła. Możesz ją uruchomić ze Steam.|O jogo não abriu. Você pode iniciá-lo pela Steam.|Игра не открылась. Её можно запустить из Steam.|El juego no se abrió. Puedes iniciarlo desde Steam.|Spelet öppnades inte. Du kan starta det från Steam.|Oyun açılmadı. Steam'den başlatabilirsin.|เกมไม่เปิดขึ้น เปิดจาก Steam ได้|لم تُفتح اللعبة. يمكنك تشغيلها من Steam.");
        Add("status_game", "Game running|游戏运行中|遊戲執行中|ゲーム実行中|게임 실행 중|Jeu en cours|Spiel läuft|Gioco in corso|Gra działa|Jogo aberto|Игра запущена|Juego abierto|Spelet körs|Oyun açık|เกมกำลังเปิด|اللعبة تعمل");
        Add("version", "Version {0}|版本 {0}|版本 {0}|バージョン {0}|버전 {0}|Version {0}|Version {0}|Versione {0}|Wersja {0}|Versão {0}|Версия {0}|Versión {0}|Version {0}|Sürüm {0}|เวอร์ชัน {0}|الإصدار {0}");
        Add("loading", "Reading steps…|正在读取步骤…|正在讀取步驟…|地点を読み込み中…|지점을 읽는 중…|Lecture des points…|Punkte werden gelesen…|Lettura dei punti…|Wczytywanie punktów…|Lendo pontos…|Чтение точек…|Leyendo puntos…|Läser punkter…|Noktalar okunuyor…|กำลังอ่านจุด…|جارٍ قراءة النقاط…");

        // Added in 2.0.0. English, Simplified and Traditional Chinese are complete; the other
        // languages fall back to English.
        Add("install", "Install mod|安装到游戏|安裝到遊戲");
        Add("uninstall", "Remove mod|从游戏卸载|從遊戲卸載");
        Add("install_done", "Installed. The next launch of the game loads it.|已安装，下次启动游戏就会加载。|已安裝，下次啟動遊戲就會載入。");
        Add("install_optional", "This copy has no scripts folder. The window still keeps steps without the mod.|这份游戏没有 scripts 目录。不装 Mod 也能照常回溯。|這份遊戲沒有 scripts 目錄。不裝 Mod 也能照常回溯。");
        Add("install_conflict", "Existing loader or mod files differ. Nothing was changed.|模组或加载器文件已有改动，已保留原文件。|模組或載入器檔案已有改動，已保留原檔案。");
        Add("unchanged", "No installed files to remove.|没有找到可卸载的文件。|沒有找到可解除安裝的檔案。");
        Add("changed", "The current or selected save changed. Compare again before restoring.|当前存档或目标记录已变化，请重新核对后再写回。|目前存檔或目標紀錄已變更，請重新核對後再寫回。");
        Add("bad_root", "Choose the game's save folder containing settings.lua or a player profile. Rewind's own folders cannot be used.|请选择包含 settings.lua 或玩家档案的游戏存档目录。不能使用 Rewind 的快照库或备份目录。|請選擇包含 settings.lua 或玩家檔案的遊戲存檔目錄。不能使用 Rewind 的快照庫或備份目錄。");
        Add("unstable", "Files are still changing. Save and quit, then try again.|存档仍在变化，请先保存并退出游戏，再重试。|存檔仍在變更，請先儲存並結束遊戲，再重試。");
        Add("retry", "Compare again|重新核对|重新核對");
        Add("profile_id", "Profile · {0}|档案 · {0}|檔案 · {0}");
        Add("destination", "Write to {0}|写入 {0}|寫入 {0}");
        Add("cannot_write", "Check write permissions on the save and backup folders.|请检查存档和备份目录的写入权限。|請檢查存檔和備份目錄的寫入權限。");
        Add("trash_entry", "In Trash. Recover before restoring.|请先从回收站恢复记录。|請先從回收筒復原紀錄。");
        Add("settings_error", "Could not save settings. Check data folder permissions.|设置未保存，请检查数据目录的写入权限。|設定未儲存，請檢查資料目錄的寫入權限。");
        Add("backup_dir", "Open backups|打开备份目录|開啟備份目錄");
        Add("uninstall_done", "Removed from the game folder.|已从游戏目录移除。|已從遊戲目錄移除。");
        Add("save_missing", "Save folder not found|找不到存档目录|找不到存檔目錄");
        Add("save_missing_hint", "Start the game once, or point Rewind at the folder.|先进一次游戏，或把 Rewind 指向存档目录。|先進一次遊戲，或把 Rewind 指向存檔目錄。");
        Add("game_folder", "Game folder|游戏目录|遊戲目錄");
        Add("mod_folder", "Mod folder|Mod 目录|Mod 目錄");
        Add("not_detected", "Not detected|没有找到|沒有找到");
        Add("copied", "Copied|已复制|已複製");
        Add("data_folder_hint", "Snapshots live in the data folder. They are plain files and can be copied.|快照都在数据目录里，是普通文件，可以直接复制。|快照都放在資料目錄裡，是普通檔案，可以直接複製。");
    }

    static void Add(string key, string packed) => Text[key] = packed;

    static string Canon(string? lang) => lang == "es-MX" ? "es" : lang ?? "en";

    public static string T(string lang, string key, params object[] args)
    {
        if (!Text.TryGetValue(key, out var packed)) return key;
        var value = Pick(packed.Split('|'), lang);
        if (args is { Length: > 0 }) value = string.Format(CultureInfo.InvariantCulture, value, args);
        return value;
    }

    /// <summary>
    /// The variant for <paramref name="lang"/>. Traditional Chinese uses the Simplified entry
    /// when its own is missing, so a Traditional Chinese window never drops to English text.
    /// </summary>
    static string Pick(string[] parts, string? lang)
    {
        var code = Canon(lang);
        var index = Array.IndexOf(Languages, code);
        if (index >= 0 && index < parts.Length && parts[index].Length > 0) return parts[index];
        if (code == "zh-TW")
        {
            var simplified = Array.IndexOf(Languages, "zh");
            if (simplified < parts.Length && parts[simplified].Length > 0) return parts[simplified];
        }
        return parts[0];
    }

    public static string Quit(string lang)
    {
        if (!QuitName.TryGetValue(Canon(lang), out var name)) name = QuitName["en"];
        return name;
    }

    public static string FromIndex(int index)
    {
        if (index < 0 || index >= GameIndex.Length) return "en";
        return GameIndex[index];
    }

    public static CultureInfo Culture(string lang)
    {
        try
        {
            return lang switch
            {
                "zh" => CultureInfo.GetCultureInfo("zh-CN"),
                "zh-TW" => CultureInfo.GetCultureInfo("zh-TW"),
                "pt" => CultureInfo.GetCultureInfo("pt-BR"),
                "es-MX" => CultureInfo.GetCultureInfo("es-MX"),
                _ => CultureInfo.GetCultureInfo(lang),
            };
        }
        catch (CultureNotFoundException)
        {
            return CultureInfo.InvariantCulture;
        }
    }

    /// <summary>Font families to try, best first. Every desktop platform has at least one of them.</summary>
    public static string[] FontCandidates(string lang) => lang switch
    {
        "zh" => new[] { "Microsoft YaHei UI", "Microsoft YaHei", "PingFang SC", "Noto Sans CJK SC", "Noto Sans SC", "Source Han Sans SC", "WenQuanYi Micro Hei", "SimHei", "SimSun", "Droid Sans Fallback" },
        "zh-TW" => new[] { "Microsoft JhengHei UI", "Microsoft JhengHei", "PingFang TC", "Noto Sans CJK TC", "Noto Sans TC", "Source Han Sans TC", "Noto Sans CJK SC", "MingLiU", "Droid Sans Fallback" },
        "ja" => new[] { "Yu Gothic UI", "Yu Gothic", "Hiragino Sans", "Hiragino Kaku Gothic ProN", "Noto Sans CJK JP", "Noto Sans JP", "Meiryo", "Droid Sans Fallback" },
        "ko" => new[] { "Malgun Gothic", "Apple SD Gothic Neo", "Noto Sans CJK KR", "Noto Sans KR", "Droid Sans Fallback" },
        "th" => new[] { "Leelawadee UI", "Leelawadee", "Thonburi", "Noto Sans Thai", "Droid Sans Fallback" },
        "ar" => new[] { "Segoe UI", "Geeza Pro", "Noto Naskh Arabic", "Noto Sans Arabic" },
        _ => new[] { "Bahnschrift", "Segoe UI", "SF Pro Text", "Helvetica Neue", "Noto Sans", "DejaVu Sans" },
    };

    public static bool IsRtl(string lang) => lang == "ar";

    /// <summary>
    /// Checks that every entry carries English, Simplified and Traditional Chinese, that no
    /// variant is empty, and that placeholders are valid.
    /// </summary>
    public static bool SelfTest()
    {
        var required = new[]
        {
            "history", "this_run", "earlier_run", "mark_undo", "mark_noundo",
            "mark_pod", "mark_at", "mark_spawn", "pin", "unpin", "back", "back_hold", "back_q", "delete",
            "delete_q", "note", "note_q", "ok", "cancel", "done", "settings", "opacity", "size", "working",
            "open_game", "today", "yesterday", "island", "grid", "turn_start", "after_action", "end_turn",
            "deploy", "region", "map", "shop", "done_battle", "pick", "turn", "manual", "saved", "same",
            "returned", "empty", "empty_title", "empty_other", "keys_hint", "appearance", "data", "confirm",
            "back_ask", "delete_ask", "open_log", "open_data", "error_title", "error_generic",
            "error_game_missing", "error_game_running", "error_snapshot", "error_start", "status_game",
            "version", "loading", "install", "uninstall", "install_done", "install_optional",
            "install_conflict", "uninstall_done", "save_missing", "save_missing_hint", "game_folder",
            "mod_folder", "not_detected", "copied", "data_folder_hint",
            "previews", "previews_on", "previews_off", "close_warning",
            "theme", "theme_light", "theme_dark", "capture", "sync_error",
        };

        foreach (var key in required.Union(Text.Keys, StringComparer.Ordinal))
        {
            if (!Text.TryGetValue(key, out var packed)) return false;
            var parts = packed.Split('|');
            // English, Chinese and Traditional Chinese are the three every entry must have.
            if (parts.Length < 3) return false;
            for (var i = 0; i < parts.Length; i++)
            {
                if (parts[i].Length == 0) return false;
                if (parts[i].IndexOf('{') < 0) continue;
                try
                {
                    string.Format(CultureInfo.InvariantCulture, parts[i], "0", "1");
                }
                catch (FormatException)
                {
                    return false;
                }
            }
        }
        for (var i = 0; i < GameIndex.Length; i++)
        {
            var code = FromIndex(i);
            if (code == "es-MX") continue;
            if (Array.IndexOf(Languages, code) < 0) return false;
        }
        return true;
    }
}
