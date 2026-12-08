using System.Collections.Generic;
using UnityEngine;

namespace AiBA.Runtime
{
    public enum AiBALanguage
    {
        ZhCN = 0,
        EnUS = 1
    }

    /// <summary>
    /// Official bilingual ZH-CN / EN-US localization catalog (SYS-10), TT-19 full sweep:
    /// 7 modes, 15 venues + picker short names & descriptions, Hero Moments, Hot Hand tiers,
    /// HUD / pause / leaderboard / score card, spot & camera labels, main menu, locker & gear
    /// catalogs, roster bios & shot labels, pregame cards & trash talk, panoramic call-for-ball,
    /// replay cinema, ranks, post-game quotes, share-card report, motion guide, Last Shot phases
    /// & challenges, match pops, intro & video-export errors. Keys marked // 新译 zh / // 新英译 are
    /// tt translations pending Codex review; unmarked pairs come from Web src/i18n.js or
    /// the Unity code itself.
    /// </summary>
    public static class AiBALocalization
    {
        private const string PrefKey = "aiba_lang_v1";
        private static AiBALanguage current = AiBALanguage.ZhCN;
        private static bool initialized;

        private static readonly Dictionary<string, (string zh, string en)> Table = new Dictionary<string, (string, string)>
        {
            { "mode.classic", ("投篮机挑战", "Rack Rush") },
            { "mode.speed100", ("百分竞速", "Speed 100") },
            { "mode.contest", ("三分大赛", "3PT Contest") },
            { "mode.practice", ("自由练习", "Free Practice") },
            { "mode.battle", ("百分大战", "Percent Battle") },
            { "mode.lastshot", ("绝杀时刻", "Clutch Shot") },
            { "mode.panoramic", ("全景投篮", "Panoramic 360") },

            { "hud.score", ("得分", "SCORE") },
            { "hud.streak", ("连中", "STREAK") },
            { "hud.accuracy", ("命中率", "FG%") },
            { "hud.retry", ("再来一局", "RETRY") },
            { "hud.menu", ("主菜单", "MENU") },
            { "hud.next_spot", ("切换点位", "NEXT SPOT") },
            { "hud.super_10pt", ("10分超远球!", "10PT SUPER!") },
            { "hud.hold_shoot", ("按住蓄力 · 顶点出手", "HOLD TO CHARGE · RELEASE AT PEAK") },
            { "hud.warmup", ("热身中", "Warming up") },
            { "hud.waiting_ball", ("等待供球 · 球架余球 {0}", "Waiting for the pass · {0} left in the rack") }, // 新英译
            { "hud.charging", ("蓄力 {0}% · 在绿色甜区松开出手", "Charging {0}% · release in the green zone") }, // 新英译
            { "hud.guide_charge", ("按住屏幕蓄力 · 松开出手 · 停在绿色甜区", "Hold to charge · release · stop in the green zone") }, // 新英译
            { "hud.guide_yellow", ("双手举入黄框蓄力出手", "Raise both hands into the yellow frame to charge and shoot") }, // 新英译
            { "hud.guide_move", ("横移寻找空位 · 双手举高要球", "Cut for space · raise both hands to call for the ball") }, // 新英译
            { "hud.intercepted", ("传球被断 · 球权丢失", "Pass intercepted · possession lost") }, // 新英译
            { "hud.target", ("目标 {0} 分 · 3/4 分球", "Target {0} pts · 3/4-pt balls") }, // 新英译
            { "hud.level_score", ("本关 {0} / {1} 分", "Level {0} / {1} pts") }, // 新英译
            { "hud.lastshot_5v5", ("5v5 关键球绝杀", "5v5 clutch winner") }, // 新英译
            { "hud.script", ("剧本 {0}/5", "Script {0}/5") }, // 新英译
            { "hud.reset_angle", ("0° 归零", "Reset to 0°") }, // 新英译
            { "hud.halfcourt_10", ("中场 10 分", "HALFCOURT 10") }, // 火焰图标由 AiBAVectorGlyphs 矢量绘制
            { "hud.hero_ball", ("英雄时刻", "Hero moment") },
            { "hud.behind", ("落后 {0} 分", "Down {0} pts") }, // 新英译
            { "hud.tied", ("平分 · 绝杀一投", "Tied — one shot to win it") }, // 新英译
            { "hud.lead", ("反超领先！", "Took the lead!") }, // 新英译
            { "hud.timer_free", ("不限时", "FREE") }, // 新译 zh
            { "hud.venue_pick", ("选择主打球馆 (7 大球场)", "Pick your home court (7 courts)") }, // 新英译
            { "hud.done", ("完成", "Done") },
            { "hud.best_streak", ("最高连中", "Best streak") },
            { "hud.spot_open", ("{0} · 10 分开放！", "{0} · 10 PTS OPEN!") }, // 新英译
            { "hud.spot_streak", ("{0} · 连中 {1}", "{0} · Streak {1}") }, // 新英译
            { "hud.spot_gain", ("{0} · 增益 {1}x", "{0} · Boost {1}x") }, // 新英译
            { "hud.level_suffix", ("第 {0} 关", "Level {0}") }, // 新英译
            { "hud.battle_you", ("你 {0}", "You {0}") }, // 新英译
            { "hud.battle_rival", ("{0} 对手", "{0} Rival") }, // 新英译
            { "hud.battle_line", ("你 {0} : {1} 对手", "YOU {0} : {1} RIVAL") },
            { "hud.camera", ("视角", "Cam") }, // 新英译
            { "hud.score_pts", ("{0} 分 · {1} 秒", "{0} PTS · {1}s") },
            { "hud.score_level", ("{0} 分 · L{1}", "{0} PTS · L{1}") },
            { "hud.made_spot", ("命中 {0}/{1} · {2}", "MADE {0}/{1} · {2}") },
            { "hud.practice_alt", ("练习模式", "Practice") }, // 新英译

            { "hero.heating_up", ("手感升温!", "HEATING UP!") },
            { "hero.on_fire", ("手感发烫!", "ON FIRE!") },
            { "hero.unstoppable", ("无人能挡!", "UNSTOPPABLE!") },
            { "hero.buzzer_beater", ("压哨绝杀!", "BUZZER BEATER!") },
            { "hero.super_10", ("超远10分命中!", "HALFCOURT 10PT!") },
            { "hero.money_ball", ("花球空心!", "MONEY BALL!") },
            { "hero.perfect_rack", ("单架全中!", "PERFECT RACK!") },

            { "venue.indoor", ("室内经典", "Classic indoor") },
            { "venue.theater90s", ("复古剧院 · 90s 转播", "Retro Theater · '90s Broadcast") },
            { "venue.outdoorSunny", ("霓虹 · 罪城街区", "Neon · Vice Block") },
            { "venue.rainyCourt", ("雨天 · 京都雨巷", "Rainy Day · Kyoto Rain Alley") },
            { "venue.flowerCourt", ("鲜花 · 天山草甸", "Flowers · Tian Shan Meadow") },
            { "venue.walkingCastle", ("风行 · 哈尔的移动城堡", "Windswept · Howl's Moving Castle") },
            { "venue.rainforest", ("热带雨林 · 森林峡谷", "Tropical Rainforest · Forest Gorge") },
            { "venue.medCliff", ("午后 · 洛杉矶海崖", "Afternoon · LA Sea Cliff") },
            { "venue.shonanCoast", ("夏末 · 湘南海岸", "Late Summer · Shonan Coast") },
            { "venue.beachSunset", ("夕阳 · 罪城海滩", "Sunset · Vice Beach") },
            { "venue.christmasEve", ("圣诞 · 雪松平安夜", "Christmas · Cedar Christmas Eve") },
            { "venue.arcticSnow", ("极光 · 雪原冰湖", "Aurora · Snowfield Ice Lake") },
            { "venue.spanishQuarter", ("红土 · 西班牙老街", "Terracotta · Spanish Old Town") },
            { "venue.lunarCrater", ("静海 · 月球陨石坑", "Tranquility · Lunar Crater") },
            { "venue.tokyoRooftop", ("东京 · 摩天楼顶夜场", "Tokyo · Rooftop Night Court") },
            { "venue.short_indoor", ("NBA 球馆", "NBA Arena") }, // 新英译
            { "venue.short_theater90s", ("复古球馆", "Retro Arena") }, // 新英译
            { "venue.short_lunar", ("月球陨石坑", "Lunar Crater") }, // 新英译
            { "venue.short_flower", ("天山鲜花球馆", "Tianshan Flower Court") }, // 新英译
            { "venue.short_castle", ("哈尔的移动城堡", "Howl's Moving Castle") }, // 新英译
            { "venue.short_rainforest", ("热带雨林球馆", "Rainforest Court") }, // 新英译
            { "venue.short_christmas", ("圣诞球馆", "Christmas Court") }, // 新英译
            { "venue.desc_indoor", ("木地板、看台与球馆灯光", "Hardwood, stands and arena lights") },
            { "venue.desc_theater90s", ("90s 转播胶片与暖琥珀穹顶", "’90s broadcast film and a warm amber dome") }, // 新英译
            { "venue.desc_lunar", ("1/6G 月尘、地球升起与日食", "1/6G moondust, Earthrise and eclipse") }, // 新英译
            { "venue.desc_flower", ("天山草甸、雷雨彩虹与日照金山", "Tianshan meadow, thunderstorm rainbows and sunlit golden peaks") }, // 新英译
            { "venue.desc_castle", ("云海甲板、蒸汽与铁链篮网", "Cloud-sea deck, steam and chain nets") }, // 新英译
            { "venue.desc_rainforest", ("树冠光束、瀑布水雾与萤火虫", "Canopy light beams, waterfall mist and fireflies") }, // 新英译
            { "venue.desc_christmas", ("雪松暖屋、西高地与彩灯树", "Cedar cabin, West Highland and a tree of lights") }, // 新英译

            { "contest.semifinal", ("半决赛", "Semifinal") },
            { "contest.final", ("决赛", "Final") },
            { "contest.board", ("半决赛榜单", "Semifinal board") },
            { "contest.advance_top2", ("前 2 名晋级决赛", "Top 2 advance to the final") },
            { "contest.advance", ("晋级决赛！", "Through to the final!") },
            { "contest.to_final", ("进入决赛", "TO THE FINAL") },
            { "contest.order_semi", ("半决赛出场顺序：", "Semifinal shooting order:") },
            { "contest.order_final", ("决赛出场顺序：", "Final shooting order:") },
            { "contest.order_redraw", ("出手顺序重新抽签 · 决赛分数定冠军", "Order redrawn — final score decides the champion") },
            { "contest.sudden_death", ("突然死亡决胜", "Sudden death") },
            { "contest.sudden_death_shot", ("突然死亡决胜球 · 各投 1 记深远三分", "Sudden death · one deep three each") },
            { "contest.tied", ("平分！突然死亡加赛！", "Tied — sudden death!") },
            { "contest.champion", ("aiBA 冠军诞生！", "CYBER COURT CHAMPION") },
            { "contest.runner_up", ("亚军 · 虽败犹荣", "Runner-up · Well Played") },
            { "contest.rules", ("经典三分赛规则：", "Classic 3PT contest rules:") },
            { "contest.round_70s", ("70 秒投完 5 个球架+2 个深远彩球", "70 seconds, 5 racks + 2 deep color balls") },
            { "contest.semi_over", ("半决赛结束", "Semifinal over") },
            { "contest.final_over", ("决赛结束", "Final over") },

            { "practice.title", ("热身结束 · {0}/3", "Warmup done · {0}/3") },
            { "practice.note_good", ("手感不错,上场吧!", "Nice touch — get in the game!") },
            { "practice.note_rhythm", ("找到节奏了吗?顶点出手是关键", "Found your rhythm? Release at the peak.") },
            { "practice.start_match", ("开始比赛 →", "Start match →") },
            { "practice.retry", ("再来 3 球", "3 more balls") },
            { "practice.guidance", ("热身 · 按住蓄力,顶点出手!", "Warmup · Hold to charge, release at the peak!") },
            { "practice.timer", ("热身", "Warm-up") },

            { "spot.left_corner", ("左底角", "Left Corner") },
            { "spot.left_wing", ("左侧 45°", "Left Wing") },
            { "spot.top", ("弧顶", "Top of arc") },
            { "spot.right_wing", ("右侧 45°", "Right Wing") },
            { "spot.right_corner", ("右底角", "Right Corner") },
            { "spot.left_deep", ("左彩球点", "Left color-ball spot") },
            { "spot.right_deep", ("右彩球点", "Right color-ball spot") },
            { "spot.halfcourt", ("中场 LOGO 超远", "Logo range") },

            { "cam.first_person", ("第一人称", "First person") },
            { "cam.follow", ("球员跟随", "Follow cam") },
            { "cam.broadcast", ("转播视角", "Broadcast cam") },
            { "cam.orbit", ("环绕视角", "ORBIT") },
            { "cam.front", ("正面视角", "FRONT") },
            { "cam.side", ("侧翼视角", "SIDE CLEAR") },
            { "cam.over_shoulder", ("过肩视角", "Over-shoulder view") }, // 新英译
            { "cam.default", ("视角", "Cam") }, // 新英译

            { "menu.title", ("aiBA 百分大战", "aiBA Percent Battle") }, // 新英译
            { "menu.slogan", ("对着空气时出手，对着篮筐时杀手", "Shoot the air, kill the rim") }, // 新英译
            { "menu.nickname", ("昵称", "Nickname") },
            { "menu.enter_nickname", ("取个球场名", "Court name") },
            { "menu.start", ("上场", "GO") },
            { "menu.start_mode", ("开始 {0} »", "Start {0} »") }, // 新英译
            { "menu.mode_rackrush_desc", ("连续供球，逐关达标，冲击最高总分。", "Feed after feed — clear each level and chase the top score.") }, // 新英译
            { "menu.mode_rackrush_desc_short", ("连续供球，逐关达标", "Feed after feed — clear each level") }, // 新英译
            { "menu.start_challenge", ("开始闯关 »", "Start the run »") }, // 新英译
            { "menu.venue", ("球馆", "Court") }, // 新英译
            { "menu.player", ("球员", "Player") }, // 新英译
            { "menu.mute", ("静音", "Mute") },
            { "menu.sound", ("声音", "Sound") }, // 新英译
            { "menu.unmute", ("开启声音", "Turn sound on") },
            { "menu.language_toggle", ("中/EN", "EN/中") }, // 新英译
            { "menu.back_home", ("返回封面", "Back to home") },
            { "menu.difficulty", ("选择难度", "Choose difficulty") },
            { "menu.difficulty_rookie", ("新秀", "Rookie") },
            { "menu.difficulty_allstar", ("全明星", "All-Star") },
            { "menu.difficulty_hof", ("名人堂", "Hall of Fame") },
            { "menu.diff_rookie_desc", ("甜区超大 · 前 70% 显示投篮条", "Wide sweet zone · meter for the first 70%") },
            { "menu.diff_allstar_desc", ("甜区收窄 · 第 2 个球架起隐藏投篮条", "Balanced zone · meter hides from rack 2") },
            { "menu.diff_hof_desc", ("甜区极窄 · 第 2 架起盲投 · 更敏感", "Tight zone · blind from rack 2 · twitchy") },
            { "menu.tag_arcade", ("街机闯关", "Arcade run") },
            { "menu.tag_warmup", ("五点热身", "Five-spot warmup") }, // 新英译
            { "menu.tag_70s", ("70 秒挑战", "70s challenge") },
            { "menu.pano_hint", ("手机随云台转动 · 球场固定 · 绕三分线自由走位出手", "Phone follows the gimbal · court fixed · move around the arc to shoot") }, // 新英译
            { "menu.pano_free", ("全景投篮 · 自由走位", "Panoramic shooting · move freely") }, // 新英译
            { "menu.locker_title", ("赛前更衣室", "Pre-game locker room") },
            { "menu.locker_hint", ("横划挑选阵容，确认后本局使用该球员。", "Pick your starter. Confirmed player dresses for the run.") },
            { "menu.confirm_starter", ("确认上场 ›", "Confirm starter ›") },
            { "menu.drag_orbit", ("拖动旋转 360° · 点击即换装 · 自动保存到本机", "Drag to orbit · tap to dress · auto-saved locally") },
            { "menu.drag_reset", ("拖动旋转 · 双击复位", "Drag · double-tap reset") }, // 新英译
            { "menu.reset", ("复位", "Reset") }, // 新英译
            { "menu.gear_lab", ("装备工坊", "Gear Lab") },
            { "menu.gear_hint", ("自由穿搭组合 · 同时只有 1 件的核心加成生效，点「设为生效」切换。", "Mix and match. Only one active item's core bonus applies.") },
            { "menu.no_gear", ("未装备", "Not equipped") },
            { "menu.no_gear_bonus", ("未装备 · 无加成", "No gear · no bonus") },
            { "menu.active_status", ("生效中", "Live") },
            { "menu.set_active", ("生效", "Active") },
            { "menu.stamina_note", ("精力 / 节能 / 回复三类加成在 Web 由精力系统驱动；Unity 精力引擎尚未移植，本轮仅记录并展示。", "Stamina / cost / recovery bonuses need the web stamina engine; recorded and shown only for now.") },
            { "menu.back_difficulty", ("‹ 返回难度", "‹ Back") }, // 新英译
            { "menu.select_court", ("选择赛场", "Choose court") },
            { "menu.court_note", ("场景只改变环境与灯光，不改变投篮和计分。", "Environment and lighting only — no gameplay change.") },
            { "menu.custom_player", ("自建球员工坊", "Custom Player Workshop") },
            { "menu.not_created", ("未创建", "Not created") }, // 新英译
            { "menu.open", ("进入 ›", "Open ›") }, // 新英译
            { "menu.now", ("当前", "Current") },
            { "menu.locker_top", ("上衣", "Top") }, // 新英译
            { "menu.locker_head", ("头部", "Head") }, // 新英译
            { "menu.locker_number", ("号码", "Number") },
            { "menu.jersey_color", ("球衣配色", "Jersey colors") },
            { "menu.top_style", ("上衣款式", "Top style") },
            { "menu.shot_template", ("投篮模板", "Shot template") },
            { "menu.head_look", ("头部造型", "Headwear") },
            { "menu.skin_tone", ("肤色", "Skin tone") },
            { "menu.hair", ("发型", "Hair") },
            { "menu.hair_color", ("发色", "Hair color") },
            { "menu.sneakers", ("球鞋配色", "Shoes") },
            { "menu.shot_speed", ("投速", "Shot speed") },
            { "menu.aim", ("准星", "Aim") },
            { "menu.sweet_zone", ("甜区窗口", "Sweet-zone window") },
            { "menu.arc", ("弧线", "Arc") },
            { "menu.overall", ("总评", "Overall") },
            { "menu.gear_note", ("球鞋 / 护腕 / 头带的实战加成仍由「装备工坊」统一定义，工坊只改外观。", "Gameplay bonuses still come from the Gear Lab; the workshop only changes looks.") },
            { "menu.save_look", ("保存外观", "Save look") }, // 新英译
            { "menu.look_saved", ("外观已保存", "Look saved") }, // 新英译
            { "menu.reset_defaults", ("恢复默认设置", "Reset to default") },
            { "menu.back", ("返回", "Back") },
            { "menu.change", ("更换 ›", "Change ›") }, // 新英译
            { "menu.court_section", ("赛场", "Court") }, // 新英译
            { "menu.shot_standard", ("标准出手", "Standard release") },
            { "menu.bench", ("替补席", "Bench") }, // 新译 zh

            { "pause.title", ("游戏已暂停", "GAME PAUSED") },
            { "pause.progress", ("当前进度：<b><color=#FFD23F>{0}</color></b>", "PROGRESS: <b><color=#FFD23F>{0}</color></b>") },
            { "pause.hint", ("可以继续、重开当前模式，或直接返回首页。", "Resume, restart this mode, or return home.") },
            { "pause.camera", ("视角 · ", "CAM · ") },
            { "pause.sound", ("声音 · ", "SOUND · ") },
            { "pause.resume", ("继续比赛", "RESUME") },
            { "pause.settings", ("游戏设置", "GAME SETTINGS") },
            { "pause.restart", ("重开当前模式", "RESTART MODE") },
            { "pause.home", ("返回首页", "RETURN HOME") },
            { "pause.frozen", ("暂停中 · 比赛时钟已冻结", "PAUSED · CLOCK FROZEN") },
            { "pause.camera_label", ("视角机位：", "CAMERA: ") },
            { "pause.audio_label", ("游戏声音：", "AUDIO: ") },
            { "pause.muted", ("已静音", "MUTED") },
            { "pause.audio_on", ("开启中", "ON") },
            { "pause.fps", ("帧率上限：{0} FPS（点此切换）", "FPS CAP: {0} FPS") },
            { "pause.resolution", ("渲染分辨率：", "RENDER SCALE: ") },
            { "pause.eco", ("省电 75%", "ECO 75%") },
            { "pause.native", ("高清 100%", "NATIVE 100%") },
            { "pause.language", ("界面语言：中文（切英文）", "LANGUAGE: EN (TO ZH)") },
            { "pause.back", ("← 返回暂停菜单", "← BACK TO PAUSE") },

            { "score.rank_line", ("排名 {0} · {1}", "RANK {0} · {1}") }, // 新译 zh
            { "score.head_100_clear", ("100 分通关！", "100 PTS CLEAR!") }, // 新译 zh
            { "score.head_speed100", ("极速 100 分", "SPEED 100") }, // 新译 zh
            { "score.head_battle_win", ("百分大战胜利！", "BATTLE VICTORY!") }, // 新译 zh
            { "score.head_cpu_100", ("对手先到 100 分", "CPU REACHED 100") }, // 新译 zh
            { "score.head_contest_win", ("三分大赛冠军！", "CONTEST WINNER") }, // 新译 zh
            { "score.head_contest_done", ("三分大赛结束", "CONTEST COMPLETE") }, // 新译 zh
            { "score.head_game_winner", ("绝杀成功！", "GAME WINNER!") }, // 新译 zh
            { "score.head_pass_intercepted", ("传球被断", "PASS INTERCEPTED") },
            { "score.head_tie_overtime", ("平分 · 加时", "TIE GAME · OVERTIME") }, // 新译 zh
            { "score.head_buzzer", ("蜂鸣结束", "BUZZER EXPIRED") }, // 新译 zh
            { "score.head_lastshot_done", ("绝杀时刻结束", "LAST SHOT COMPLETE") }, // 新译 zh
            { "score.head_level_clear", ("本关通关", "LEVEL CLEAR") }, // 新译 zh
            { "score.head_run_complete", ("本局结束", "RUN COMPLETE") }, // 新译 zh
            { "score.best", ("最佳：{0} 分 · 已同步。", "Best: {0} PTS · Score synced.") }, // 新译 zh
            { "score.final", ("最终比分：你 {0} : {1} 对手（{2} 秒）", "Final Score: YOU {0} : {1} CPU ({2}s)") }, // 新译 zh
            { "score.made_line", ("命中：{0} / {1}（{2}%）", "Made: {0} / {1} ({2}%)") }, // 新译 zh
            { "score.replay_shot", ("回放投篮", "Replay Shot") }, // 新译 zh
            { "score.retry_sync", ("重试同步分数", "Retry Score Sync") }, // 新译 zh
            { "score.made_label", ("命中", "Makes") },
            { "score.pts_label", ("得分", "PTS") },
            { "score.last_shot_done", ("绝杀完成", "Last Shot complete") }, // 新译 zh
            { "score.summary_line", ("得分：{0} 分 · 用时：{1} 秒", "Score: {0} PTS · Time: {1}s") }, // 新译 zh
            { "score.summary_target", ("得分：{0} / {1} 分（目标 {2}）", "Score: {0} / {1} PTS (Target {2})") }, // 新译 zh
            { "score.final_lastshot", ("最终比分：{0} : {1} · {2} 秒", "Final Score: {0} : {1} · {2}s") }, // 新译 zh
            { "score.final_target", ("最终比分：{0} 分（目标 {1}）", "Final Score: {0} PTS (Target {1})") }, // 新译 zh

            { "board.title", ("全球排行榜", "Global leaderboard") },
            { "board.all_time", ("全球总榜", "Global all-time") },
            { "board.today", ("今日榜", "Today") },
            { "board.today_global", ("今日全球记录", "Today's global records") },
            { "board.player", ("玩家", "Player") },
            { "board.made", ("命中", "Makes") },
            { "board.missed", ("未中", "Missed") }, // 新英译
            { "board.coming_soon", ("三分大赛云端榜稍后接入", "3PT cloud board coming soon") },
            { "board.unnamed", ("未命名球员", "Unnamed player") },
            { "board.offline_queued", ("已进入离线队列", "Queued offline") },
            { "board.auto_retry", ("网络恢复后自动补交 · {0} 条待同步", "AUTO RETRY ON RECONNECT · {0} PENDING") },
            { "board.global_rank", ("全球排名 #{0} / {1}", "GLOBAL RANK #{0} / {1}") }, // 新译 zh
            { "board.awaiting_rank", ("等待全球排名", "Waiting for global rank") },
            { "board.mode_rackrush", ("投篮机闯关", "Rack Rush") },
            { "board.sub_highscore", ("最高总分", "High Score") },
            { "board.sub_first100", ("100 分冲线", "First to 100") }, // 新英译
            { "board.sub_first_to_100", ("先到 100", "First to 100") },
            { "board.sub_70s", ("经典 70 秒", "Classic 70s") }, // 新英译
            { "board.sub_daily", ("每日一次", "Once per day") },
            { "board.metric_score", ("分数", "Score") },
            { "board.metric_time", ("用时", "Time") },
            { "board.metric_result", ("结果", "Result") }, // 新英译
            { "board.touch", ("触屏控制", "Touch") },

            { "pano.call", ("要球", "Call for the ball") }, // 新英译
            { "pano.call_button", ("要球 →", "Call for the ball →") }, // 新英译
            { "pano.catching", ("接球中", "Receiving the pass") },
            { "pano.set_ready", ("停稳 · 双手合到腰前蓄力", "Set — bring both hands together at your waist to charge") }, // 新英译
            { "pano.not_ready", ("体感未就绪 · 点「要球」", "Motion not ready — tap Call for the ball") }, // 新英译
            { "pano.raise_hand", ("单手举到脸侧，稍停一下要球", "Raise one hand to your face and hold to call for the ball") }, // 新英译
            { "pano.move_call", ("自由走位 · 停稳后举手要球", "Move freely — stop, then raise a hand to call for the ball") }, // 新英译
            { "pano.tap_call", ("点「要球」让队友传球", "Tap Call for the ball to get the pass") }, // 新英译
            { "pano.stop_first", ("先停稳，再点「要球」", "Stop first, then tap Call for the ball") }, // 新英译

            { "replay.title", ("精彩回放", "Replay") }, // 新英译
            { "replay.skip", ("跳过 ≫", "Skip »") },
            { "replay.cam", ("机位 1 · 侧翼跟踪", "Cam 1 · Wing tracking") }, // 新英译

            { "rank.legendary", ("传奇", "Legendary") },
            { "rank.elite", ("精英", "Elite") },
            { "rank.steady", ("稳定", "Steady") },
            { "rank.hot_hand", ("热手", "Hot Hand") },
            { "rank.rookie", ("新兵", "Rookie") },
            { "rank.grinder", ("加练", "Grinder") },
            { "rank.ash", ("灰色地带", "Gray zone") },

            { "post.title", ("赛后金句", "POST GAME CODE") }, // 新译 zh
            { "post.s", ("手感发烫，今晚这座球馆属于你。", "On fire — this arena is yours tonight.") }, // 新英译
            { "post.a", ("节奏已在线，再加两记连中就是传奇。", "Your rhythm is locked in — two more makes in a row and you're a legend.") }, // 新英译
            { "post.b", ("稳住起跳节奏，甜区就在指尖。", "Hold your jump rhythm — the sweet zone is right at your fingertips.") }, // 新英译

            { "gear.cat_shoes", ("球鞋", "Shoes") },
            { "gear.cat_sleeve", ("护臂护腕", "Sleeve") }, // 新英译
            { "gear.cat_knee", ("护膝腿套", "Knee") }, // 新英译
            { "gear.cat_compression", ("压缩内搭", "Compression") }, // 新英译
            { "gear.cat_head", ("头部装扮", "Headgear") },
            { "gear.stat_speed", ("投速", "Shot speed") },
            { "gear.stat_aim", ("准星", "Aim") },
            { "gear.stat_clutch", ("关键", "Clutch") },
            { "gear.stat_stamina", ("精力", "Stamina") },
            { "gear.stat_recovery", ("回复", "Regen") },
            { "gear.stat_cost", ("节能", "Efficiency") },
            { "gear.bonus_charge", ("投射蓄力", "Shot charge") }, // 新英译
            { "gear.bonus_aim_zone", ("准星甜区", "Aim sweet zone") }, // 新英译
            { "gear.bonus_stamina_max", ("精力上限", "Stamina max") }, // 新英译
            { "gear.bonus_stamina_regen", ("精力恢复", "Stamina recovery") }, // 新英译
            { "gear.bonus_clutch_aim", ("关键时刻准星", "Clutch aim") }, // 新英译
            { "gear.bonus_stamina_cost", ("精力消耗", "Stamina cost") }, // 新英译
            { "gear.bonus_clutch_aim_short", ("关键准星", "Clutch aim") }, // 新英译
            { "gear.flavor_elbow_guard", ("肘部防护", "Elbow guard") }, // 新英译
            { "gear.flavor_thick_feel", ("加厚手感", "Padded feel") }, // 新英译
            { "gear.flavor_trend_band", ("潮流手环", "Trend band") }, // 新英译
            { "gear.flavor_impact", ("对抗减震", "Impact cushioning") }, // 新英译
            { "gear.flavor_leg_support", ("腿部支撑", "Leg support") }, // 新英译
            { "gear.flavor_light_load", ("减轻负荷", "Lighter load") }, // 新英译
            { "gear.flavor_core_guard", ("核心防护", "Core guard") }, // 新英译
            { "gear.flavor_breathable", ("高弹排汗", "Stretchy sweat-wicking") }, // 新英译
            { "gear.flavor_snug", ("极致贴合", "Snug fit") }, // 新英译
            { "gear.flavor_warmth", ("全臂锁温", "Full-arm warmth") }, // 新英译
            { "gear.item_shoes_blaze", ("疾风橙", "Gale Orange") },
            { "gear.item_shoes_anchor", ("稳踏青", "Steady Teal") },
            { "gear.item_shoes_marathon", ("长跑灰", "Marathon Gray") },
            { "gear.item_shoes_spring", ("回弹紫", "Rebound Purple") },
            { "gear.item_sleeve_steady", ("稳定白护臂", "Steady White Sleeve") }, // 新英译
            { "gear.item_sleeve_ice", ("冷血黑护臂", "Cold-Blooded Black Sleeve") }, // 新英译
            { "gear.item_sleeve_snap", ("快弹红护臂", "Quick-Bounce Red Sleeve") }, // 新英译
            { "gear.item_sleeve_hex", ("蜂窝防撞肘", "Hex Guard Elbow") }, // 新英译
            { "gear.item_sleeve_wrist_terry", ("毛圈吸汗腕", "Terry Sweat Wristband") }, // 新英译
            { "gear.item_sleeve_wrist_bands", ("硅胶双手环", "Silicone Twin Bands") }, // 新英译
            { "gear.item_sleeve_saver", ("节能蓝护臂", "Saver Blue Sleeve") }, // 新英译
            { "gear.item_knee_hex_black", ("黑蜂窝双膝", "Black Hex Knee Pair") }, // 新英译
            { "gear.item_knee_sleeve_white", ("加压长腿套", "Compression Long Leg Sleeve") }, // 新英译
            { "gear.item_knee_strap_pro", ("战术髌骨带", "Tactical Patella Strap") }, // 新英译
            { "gear.item_knee_single_black", ("单侧神射膝", "Sharpshooter Single Knee") }, // 新英译
            { "gear.item_comp_hex_black", ("黑蜂窝短袖", "Black Hex Short Sleeve") }, // 新英译
            { "gear.item_comp_pro_white", ("白风暴短袖", "White Storm Short Sleeve") }, // 新英译
            { "gear.item_comp_tank_dark", ("无袖黑武士", "Sleeveless Dark Warrior") }, // 新英译
            { "gear.item_comp_long_volt", ("电光黑长袖", "Volt Black Long Sleeve") }, // 新英译
            { "gear.item_band_gold", ("冷静金", "Cool Gold") },
            { "gear.item_band_focus", ("专注青", "Focus Cyan") },
            { "gear.item_band_iron", ("铁人绿", "Iron Green") },
            { "gear.item_band_volt", ("闪电黄", "Lightning Yellow") },
            { "gear.item_head_mask", ("黑面具", "Black Mask") },
            { "gear.item_head_cap", ("棒球帽", "Ball Cap") },
            { "gear.item_head_shades", ("太阳镜", "Shades") },
            { "gear.item_head_hoodie", ("连帽衫", "Hoodie (up)") },
            { "gear.item_head_weird", ("奇葩头套", "Weird headgear") },

            { "locker.custom_player", ("自建球员", "Custom player") },
            { "locker.jersey_laker", ("湖人紫金", "Laker purple & gold") },
            { "locker.jersey_celtic", ("凯尔特", "Celtics green") }, // 新英译
            { "locker.jersey_bull", ("公牛红黑", "Bulls red & black") },
            { "locker.jersey_warrior", ("勇士蓝金", "Warrior blue & gold") },
            { "locker.jersey_heat", ("热火酒红", "Heat wine red") },
            { "locker.jersey_knick", ("尼克斯", "Knicks blue & orange") }, // 新英译
            { "locker.jersey_spur", ("马刺黑银", "Spurs black & silver") },
            { "locker.jersey_sun", ("太阳紫橙", "Suns purple & orange") },
            { "locker.skin_light", ("浅肤", "Light") },
            { "locker.skin_tan", ("小麦", "Tan") },
            { "locker.skin_brown", ("深棕", "Deep brown") },
            { "locker.skin_dark", ("黑棕", "Dark") },
            { "locker.haircolor_black", ("黑", "Black") },
            { "locker.haircolor_brown", ("棕", "Brown") },
            { "locker.haircolor_gold", ("金", "Blond") },
            { "locker.haircolor_grey", ("灰白", "Ash") },
            { "locker.top_vest", ("球衣背心", "Jersey tank") },
            { "locker.top_vest_desc", ("经典无袖，露臂最利落", "Classic sleeveless — arms free, cleanest look") }, // 新英译
            { "locker.top_hoodie", ("连帽衫", "Hoodie (up)") },
            { "locker.top_hoodie_desc", ("帽子戴头上，街头训练感", "Hood up — street-training vibe") }, // 新英译
            { "locker.top_sweater", ("套头卫衣", "Pullover hoodie") },
            { "locker.top_sweater_desc", ("长袖+垂帽，冷天加练风", "Long sleeves, hanging hood — cold-day grind") }, // 新英译
            { "locker.hair_short", ("短发", "Short hair") },
            { "locker.hair_fade", ("渐变寸头", "Fade") },
            { "locker.hair_buzz", ("板寸", "Crew cut") },
            { "locker.hair_afro", ("爆炸头", "Afro") },
            { "locker.hair_cornrows", ("脏辫", "Dreads") },
            { "locker.hair_ponytail", ("高马尾", "High ponytail") },
            { "locker.hair_bun", ("发髻", "Bun") },
            { "locker.hair_flattop", ("平头", "Buzz cut") },
            { "locker.head_band", ("头带", "Headband") },
            { "locker.head_band_desc", ("准星小增益，无明显短板", "Small aim boost, no real downside") }, // 新英译
            { "locker.head_mask", ("面具", "Mask") },
            { "locker.head_mask_desc", ("关键气场强，视野略窄", "Strong clutch aura, slightly narrower view") }, // 新英译
            { "locker.head_cap", ("帽子", "Cap") },
            { "locker.head_cap_desc", ("稳定一点，出手慢一点", "A bit steadier, a bit slower to release") }, // 新英译
            { "locker.head_shades", ("太阳镜", "Shades") },
            { "locker.head_shades_desc", ("看起来冷，起手略慢", "Looks cool, slightly slower to start") }, // 新英译
            { "locker.head_mascot", ("奇葩头套", "Weird headgear") },
            { "locker.head_mascot_desc", ("移动感强，准星明显变窄", "Stronger movement feel, aim clearly narrower") }, // 新英译
            { "locker.shot_speed", ("快射型", "Quick-shot") },
            { "locker.shot_speed_tag", ("快", "Speed") },
            { "locker.shot_speed_desc", ("出手最快，甜区更窄", "Fastest release, narrower sweet zone") }, // 新英译
            { "locker.shot_speed_label", ("极速出手", "Lightning release") },
            { "locker.shot_speed_arc", ("平快急停", "Flat quick stop") },
            { "locker.shot_steady", ("稳定型", "Steady type") },
            { "locker.shot_steady_tag", ("稳", "Control") },
            { "locker.shot_steady_desc", ("甜区更宽，节奏普通", "Wider sweet zone, ordinary rhythm") }, // 新英译
            { "locker.shot_steady_label", ("稳定出手", "Steady release") },
            { "locker.shot_steady_arc", ("标准稳弧", "Standard steady arc") },
            { "locker.shot_high", ("高弧型", "High-arc") },
            { "locker.shot_high_tag", ("弧", "Arc") },
            { "locker.shot_high_desc", ("弧线漂亮，起手偏慢", "Pretty arc, slower to start") }, // 新英译
            { "locker.shot_high_label", ("舒展高出手", "Smooth high release") },
            { "locker.shot_high_arc", ("高弧慢射", "High slow arc") },
            { "locker.shot_clutch", ("关键型", "Clutch") },
            { "locker.shot_clutch_tag", ("杀", "Clutch") },
            { "locker.shot_clutch_desc", ("关键更强，常规一般", "Stronger in the clutch, ordinary otherwise") }, // 新英译
            { "locker.shot_clutch_label", ("关键出手", "Clutch release") },
            { "locker.shot_clutch_arc", ("关键中高弧", "Clutch mid-high arc") },

            { "roster.n24_name", ("N-24 夜航者", "N-24 Nightrunner") },
            { "roster.n24_desc", ("VOXEL PRO 原型 · 双层战衣", "VOXEL PRO prototype · dual-layer kit") },
            { "roster.n24_shot", ("节奏快射", "Quick-rhythm release") },
            { "roster.desc_curry", ("四届总冠军 · 历史三分王", "4× champion · all-time 3PT king") }, // 新英译
            { "roster.desc_harden", ("三届得分王 · 左手后撤步", "3× scoring champ · lefty step-back") }, // 新英译
            { "roster.desc_durant", ("两届FMVP · 四届得分王", "2× Finals MVP · 4× scoring champ") },
            { "roster.desc_doncic", ("得分王 · 后撤步三分", "Scoring champ · Step-back threes") },
            { "roster.desc_nowitzki", ("2011总冠军+FMVP · 金鸡独立", "2011 champ + Finals MVP · One-legged fadeaway") },
            { "roster.desc_irving", ("2016总冠军 · 抢七关键三分", "2016 champ · Game 7 dagger") },
            { "roster.desc_thompson", ("四届总冠军 · 单节37分", "4× champion · 37 in a quarter") }, // 新英译
            { "roster.desc_allen", ("两届总冠军 · 致命底角", "2× champion · deadly corner") }, // 新英译
            { "roster.desc_bird", ("三届总冠军 · 三届MVP", "3× champion · 3× MVP") }, // 新英译
            { "roster.desc_miller", ("五届全明星 · 关键三分", "5× All-Star · clutch threes") }, // 新英译
            { "roster.desc_lillard", ("八届全明星 · 超远三分", "8× All-Star · deep threes") }, // 新英译
            { "roster.desc_korver", ("全明星射手 · 接球投篮", "All-Star shooter · catch-and-shoot") }, // 新英译
            { "roster.desc_stojakovic", ("两届三分大赛冠军", "2-time 3PT Contest champion") },
            { "roster.desc_ionescu", ("WNBA全明星 · 三分大赛纪录", "WNBA All-Star · 3PT Contest record") }, // 新英译
            { "roster.desc_taurasi", ("三届WNBA总冠军 · 历史得分王", "3× WNBA champ · all-time scoring leader") }, // 新英译
            { "roster.desc_suebird", ("四届WNBA总冠军 · 传奇控卫", "4× WNBA champ · legendary point guard") }, // 新英译
            { "roster.shot_harden", ("左手后撤", "Lefty step-back") },
            { "roster.shot_durant", ("无解高点", "Unguardable high release") },
            { "roster.shot_doncic", ("慢速后撤", "Slow step-back") },
            { "roster.shot_nowitzki", ("后仰高点", "High fadeaway") },
            { "roster.shot_irving", ("丝滑急停", "Silky pull-up") },
            { "roster.shot_thompson", ("快速定点", "Quick set shot") },
            { "roster.shot_allen", ("标准快出手", "Standard quick release") },
            { "roster.shot_bird", ("沉稳高出手", "Composed high release") },
            { "roster.shot_lillard", ("快速远射", "Quick deep range") },
            { "roster.shot_korver", ("极速接投", "Instant catch-and-shoot") },
            { "roster.shot_stojakovic", ("舒展出手", "Smooth release") },
            { "roster.shot_ionescu", ("快速出手", "Quick release") },
            { "roster.shot_taurasi", ("冷血出手", "Cold-blooded release") },
            { "roster.shot_suebird", ("节奏出手", "Rhythm release") },
            { "roster.cover_legend", ("封面传奇", "Cover legend") }, // 新英译
            { "roster.shot_kobe", ("沉稳后仰", "Composed fadeaway") },
            { "roster.shot_jordan", ("滞空出手", "Hang-time release") },
            { "roster.shot_iverson", ("快速拔起", "Quick rise") },
            { "roster.shot_carter", ("高点出手", "High-point release") },
            { "roster.shot_mcgrady", ("舒展远射", "Smooth deep ball") },

            { "onboard.battle_title", ("百分大战 100", "Percent Battle 100") },
            { "onboard.start_battle", ("开始百分大战", "Start Percent Battle") },
            { "onboard.rackrush_pick", ("选择投篮机玩法", "Choose your machine mode") },
            { "onboard.daily_title", ("每日挑战 · 绝杀时刻", "Daily Challenge · Clutch Shot") },
            { "onboard.enter_daily", ("进入今日挑战", "Enter today's challenge") }, // 新英译
            { "onboard.pano_title", ("全景投篮 · 云台环绕", "Panoramic shooting · gimbal orbit") }, // 新英译
            { "onboard.enter_pano", ("进入全景投篮", "Enter panoramic shooting") }, // 新英译
            { "onboard.contest_title", ("三分挑战", "3PT Challenge") },
            { "onboard.start_contest", ("开始三分挑战", "Start 3PT Challenge") },
            { "onboard.hint_charge", ("按住屏幕蓄力 · 松开出手", "Hold to charge · release to shoot") },
            { "onboard.hint_rackrush", ("投篮机连续供球 · 跟上节奏连续出手", "The rack feeds continuously — keep the rhythm and shoot") }, // 新英译

            { "pregame.card_intro", ("对位介绍", "The matchup") },
            { "pregame.talk_1", ("三分线外是我的地盘。", "Beyond the arc is my turf.") },
            { "pregame.talk_2", ("今晚我让你两个花球。", "I'll spot you two money balls tonight.") },
            { "pregame.talk_3", ("方块小子,回家再练十年。", "Go home and practice ten more years, blockhead.") },
            { "pregame.talk_4", ("我闭着眼都比你准。", "I shoot better with my eyes closed.") },
            { "pregame.talk_5", ("听到观众在喊谁的名字了吗?", "Hear whose name they're chanting?") },
            { "pregame.talk_6", ("希望你的手别抖。", "Hope your hands don't shake.") },
            { "pregame.max_rivals", ("最多指定 3 名对手", "Up to 3 opponents") },
            { "pregame.rivals_locked", ("对手已锁定", "Opponents locked") },
            { "pregame.back_random", ("已切回随机对手", "Back to random opponents") },
            { "pregame.random_rival", ("随机对手", "Random opponents") },
            { "pregame.random_one", ("每局从球星池随机抽一位对手", "A random rival from the pool each game") },
            { "pregame.random_23", ("每局随机抽 2~3 名对手", "2–3 random rivals each game") },
            { "pregame.picked_1v1", ("已指定 1v1 对手", "1v1 rival locked") },
            { "pregame.picked_n", ("已指定 {0} 名 · 其余随机补位", "{0} locked · rest random") },
            { "pregame.picked_3", ("已指定 3 名对手", "3 rivals locked") },
            { "pregame.change_rival", ("换对手 ›", "Swap opponents ›") },
            { "pregame.pick_rival", ("选择对手", "Choose opponents") },
            { "pregame.pick_battle", ("百分大战 · 选 1 名对手，和你同场竞投", "Percent Battle · pick 1 rival to shoot alongside you") },
            { "pregame.pick_contest", ("三分大赛 · 最多选 3 名，没选满的位置随机补位", "3PT Contest · up to 3 rivals; empty slots fill randomly") },
            { "pregame.rival", ("对手", "Opponent") },
            { "pregame.rival_n", ("对手 {0}", "Rival {0}") }, // 新英译
            { "pregame.random", ("随机", "Random") },
            { "pregame.confirm_rival", ("确认对手", "Confirm opponents") },
            { "pregame.all_random", ("全部随机", "All random") },
            { "pregame.back_settings", ("返回设置", "Back to setup") },
            { "pregame.your_player", ("你的球员", "Your player") },
            { "pregame.first_to_win", ("先到 {0} 分获胜", "FIRST TO {0} WINS") },
            { "pregame.first_to", ("先到\n{0}", "FIRST TO\n{0}") },
            { "pregame.rating_3pt", ("三分能力", "3PT rating") },
            { "pregame.rating_3pt_n", ("三分能力 {0}", "3PT RATING {0}") },
            { "pregame.sweet_zone", ("甜区", "Sweet zone") },
            { "pregame.ball_collide", ("篮球可碰撞", "BALL COLLISION") },
            { "pregame.view_rules", ("查看完整规则", "View full rules") },
            { "pregame.rule_meter", ("前 70% 显示投篮条，最后 30% 靠手感。", "Meter shows for the first 70%, then feel only.") },
            { "pregame.rule_meter_n", ("前 {0} 球显示投篮条，之后靠手感出手。", "Meter shows for the first {0} shots, then feel only.") },
            { "pregame.rule_battle", ("两人同时开投，率先达到 {0} 分获胜。", "Both shoot at once. First to {0} wins.") },
            { "pregame.rule_spots", ("点击场上光圈切换投篮点；普通点和彩球点用完后需要恢复。", "Tap court rings to switch spots. Normal and money spots refill after use.") },
            { "pregame.rule_collide", ("对手与你同场竞投，空中的篮球可能碰撞改变结果。", "Your rival shoots alongside you; airborne balls can collide and change results.") },
            { "pregame.start_battle", ("开战!", "Tip-off!") },
            { "pregame.pixel_night", ("今晚的像素之夜 · {0} 人半决赛 · 前 2 名晋级决赛", "Pixel night · {0}-player semifinal · top 2 advance") },
            { "pregame.order_live", ("出手顺序随机抽签 · 对手比赛全程直播", "Shooting order drawn at random · opponent plays live") },
            { "pregame.order_draw", ("出手顺序 · 随机抽签", "Shooting order · random draw") }, // 新英译
            { "pregame.you", ("你", "You") },
            { "pregame.you_line", ("你 (YOU)  #{0}", "YOU  #{0}") },
            { "pregame.warmup", ("热身练习 (3球)", "Warm-up (3 balls)") },
            { "pregame.start_now", ("直接开赛 →", "Play now →") },

            { "share.title_rainmaker", ("三分雨制造机", "Rainmaker") },
            { "share.title_menace", ("球馆狠人", "Arena menace") },
            { "share.title_sniper", ("街区神射手", "Block sniper") },
            { "share.title_captain", ("街头小队长", "Street captain") },
            { "share.title_beginner", ("篮球初学者", "Hoops beginner") },
            { "share.title_rookie", ("加练新兵", "Extra-reps rookie") },
            { "share.title_fresh", ("新兵蛋子", "Fresh recruit") },
            { "share.stat_power", ("力量爆发", "Power burst") }, // 新英译
            { "share.stat_arc", ("弧度控制", "Arc control") }, // 新英译
            { "share.stat_buzzer", ("压哨关键", "Buzzer clutch") }, // 新英译
            { "share.stat_zone", ("甜区稳定", "Steady sweet zone") }, // 新英译
            { "share.stat_hot", ("热手连中", "Hot-hand streak") }, // 新英译
            { "share.shooter_id", ("射手身份", "Shooter identity") }, // 新英译
            { "share.makes", ("投篮命中", "Shots made") }, // 新英译
            { "share.official", ("官方认证", "Officially certified") }, // 新英译
            { "share.poster_size", ("1080×1920 战报", "1080×1920 game report") }, // 新英译
            { "share.title_line", ("本场称号 · 「{0}」", "Tonight’s title · “{0}”") }, // 新英译
            { "share.next_game", ("下一场，换你接管最后一投。", "Next game, you take the last shot.") }, // 新英译
            { "share.generated", ("战报已生成 · 1080×1920 PNG", "Report ready · 1080×1920 PNG") }, // 新英译
            { "share.saved", ("战报已保存 ({0}) · 发到朋友圈吧!", "Report saved ({0}) · share it to Moments!") }, // 新英译
            { "share.close", ("关闭战报", "Close report") }, // 新英译

            { "guide.touch_switched", ("已切回触屏 · 按住屏幕蓄力出手", "Switched to Touch · Hold screen to shoot") },
            { "guide.motion_camera", ("体感摄像头", "Motion Camera") }, // 新译 zh
            { "guide.use_touch", ("使用触屏", "Use Touch") }, // 新译 zh
            { "guide.waiting_start", ("等待启动…", "Waiting to start…") }, // 新英译
            { "guide.cam_off", ("摄像头权限未开", "Camera access off") },
            { "guide.target_lost", ("目标脱离画面", "Target out of frame") }, // 新英译
            { "guide.calibrating", ("举手校准中…", "Raise your hand to calibrate…") }, // 新英译
            { "guide.charging", ("蓄力中 · 保持动作", "Charging — hold the pose") }, // 新英译
            { "guide.released", ("已出手!", "Shot released!") }, // 新英译
            { "guide.raise_hands", ("请举起双手", "Raise both hands") }, // 新英译
            { "guide.open_settings", ("打开设置", "Open Settings") },
            { "guide.cam_help", ("在设置中开启摄像头以使用体感，或改用触屏。", "Enable Camera in Settings to use motion, or play with Touch.") }, // 新译 zh
            { "guide.release_zone", ("出手区", "Release zone") }, // 新译 zh
            { "guide.charge_zone", ("蓄力区", "Charge zone") }, // 新译 zh
            { "guide.uncover", ("露出摄像头、亮出双手，或改用触屏。", "Uncover camera, show hands, or use Touch.") }, // 新译 zh
            { "guide.lift_green", ("任一只手举进绿色区。", "Lift either hand into green.") }, // 新译 zh
            { "guide.hold_yellow", ("双手保持在黄色区。", "Hold both hands in yellow.") }, // 新译 zh

            { "phase.idle", ("待机", "Idle") }, // 新译 zh
            { "phase.live", ("实战中", "Live Play") }, // 新译 zh
            { "phase.catch_shoot", ("接球就投", "Catch and Shoot") }, // 新译 zh
            { "phase.ball_flight", ("球在飞行", "Ball in Flight") }, // 新译 zh
            { "phase.game_winner", ("绝杀", "Game Winner") }, // 新译 zh
            { "phase.missed", ("未命中", "Missed Shot") }, // 新译 zh
            { "phase.buzzer", ("蜂鸣结束", "Buzzer Expired") }, // 新译 zh
            { "phase.interlude", ("中场休息", "Interlude") }, // 新译 zh
            { "phase.pass_flight", ("传球飞行中", "Pass in Flight") }, // 新译 zh
            { "phase.overtime", ("加时", "Overtime") }, // 新译 zh
            { "phase.foul", ("犯规", "Foul Call") }, // 新译 zh
            { "phase.freethrow_ready", ("罚球就绪", "Free Throw Ready") }, // 新译 zh
            { "phase.freethrow_pause", ("罚球暂停", "Free Throw Pause") }, // 新译 zh

            { "lastshot.title_finals", ("总决赛 · 最后 7 秒", "THE LAST SHOT") }, // 新译 zh
            { "lastshot.title_game7", ("抢七 · 最后 6 秒", "GAME SEVEN") }, // 新译 zh
            { "lastshot.title_corner", ("客场绝杀 · 最后 5 秒", "CORNER BURIED") }, // 新译 zh
            { "lastshot.title_tmac", ("麦迪时刻 · 35 秒 13 分", "T-MAC 35s · 13 PTS") }, // 新译 zh
            { "lastshot.title_offball", ("弱侧的十二秒", "Twelve Seconds on the Weak Side") },
            { "lastshot.sub_finals", ("总决赛 · 第四节最后 7 秒", "The Finals · final 7 seconds of Q4") },
            { "lastshot.sub_game7", ("抢七 · 第四节最后 6 秒", "Game 7 · final 6 seconds of Q4") },
            { "lastshot.sub_corner", ("客场 · 平局 · 最后 5 秒", "On the road · tied · 5 seconds left") },
            { "lastshot.sub_tmac", ("麦迪时刻 · 35 秒 13 分完整剧情", "T-Mac moment · the full 35-second, 13-point run") }, // 新英译
            { "lastshot.sub_offball", ("抢七 · 五对五体感实战", "Game 7 · Five-on-five motion play") },

            { "pops.match_point", ("赛点阶段", "MATCH POINT PHASE") }, // 新译 zh
            { "pops.final_run", ("最后冲刺", "Final sprint") },

            { "intro.skip", ("跳过", "Skip") },
            { "intro.shoot_hint", ("按住或点击投出这一球", "Hold or tap to shoot this ball") }, // 新英译

            { "export.no_replay", ("无法回放。", "Replay is unavailable.") }, // 新译 zh
            { "export.start_fail", ("无法开始导出视频。", "Unable to start video export.") }, // 新译 zh
            { "export.frame_fail", ("第 {0} 帧回放导出失败。", "Replay frame {0} could not be exported.") }, // 新译 zh
            { "export.video_timeout", ("视频编码在第 {0} 帧超时。", "Video encoder timed out at frame {0}.") }, // 新译 zh
            { "export.audio_timeout", ("音频编码在第 {0} 帧超时。", "Audio encoder timed out at frame {0}.") }, // 新译 zh
            { "export.finish_fail", ("无法完成视频。", "Unable to finish the video.") }, // 新译 zh
            { "export.too_long", ("视频耗时过长，未能完成。", "The video took too long to finish.") }, // 新译 zh
                };

        public static AiBALanguage Current
        {
            get
            {
                if (!initialized)
                {
                    initialized = true;
                    int saved = PlayerPrefs.GetInt(PrefKey, 0);
                    current = saved == 1 ? AiBALanguage.EnUS : AiBALanguage.ZhCN;
                }
                return current;
            }
        }

        public static void SetLanguage(AiBALanguage lang)
        {
            initialized = true;
            current = lang;
            PlayerPrefs.SetInt(PrefKey, lang == AiBALanguage.EnUS ? 1 : 0);
        }

        public static void ToggleLanguage()
        {
            SetLanguage(Current == AiBALanguage.ZhCN ? AiBALanguage.EnUS : AiBALanguage.ZhCN);
        }

        public static string T(string key)
        {
            if (Table.TryGetValue(key, out var pair))
                return Current == AiBALanguage.ZhCN ? pair.zh : pair.en;
            return key;
        }
    }
}
