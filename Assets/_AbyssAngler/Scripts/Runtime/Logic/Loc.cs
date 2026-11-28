// 对应原型 loc.js：中英文本表。Unity 读取系统语言；可在标题页切换。
// Loc.T(中文原文, ...args) → 当前语言的字符串
using System;
using System.Collections.Generic;

namespace AbyssAngler
{
    public static class Loc
    {
        public static bool IsEn = false;

        static readonly Dictionary<string, string> EN = new()
        {
            {"鱼满堂", "A ROOMFUL OF FISH"},
            {"在家里钓深海的鱼", "Fish the deep sea from your living room"},
            {"Tripo XR 出品", "Tripo XR Developers"}, {"开始游戏", "START"}, {"继续游戏", "CONTINUE"}, {"退出游戏", "QUIT"}, {"设置", "SETTINGS"},
            {"捏一下木牌，开始", "Pinch the sign to begin"},
            {"切换语言", "Language"},
            // 时段
            {"morning", "Morning"}, {"noon", "Noon"}, {"dusk", "Dusk"}, {"night", "Night"},
            {"晨", "Morning"}, {"午", "Noon"}, {"黄昏", "Dusk"}, {"夜", "Night"},
            // 天气
            {"晴", "Clear"}, {"雨", "Rain"}, {"雷雨", "Thunderstorm"}, {"雾", "Fog"},
            {"第 {0} 天", "Day {0}"},
            // 层
            {"浅水", "Shallows"}, {"中层", "Midwater"}, {"深层", "The Deep"}, {"深渊", "The Abyss"},
            // 饵
            {"面团", "Dough"}, {"虾", "Shrimp"}, {"萤石饵", "Glowstone Lure"}, {"香饵", "Sweet Bait"},
            {"雷饵", "Storm Lure"}, {"月光饵", "Moonlight Lure"},
            // 商店
            {"线长 {0} 米", "Line {0} m"}, {"线强 {0} 档", "Line strength {0}"},
            {"夜灯", "Night Lamp"}, {"好运浮漂", "Lucky Float"},
            {"{0} 文", "{0} coins"}, {"钱不够", "Not enough coins"}, {"已售完", "Sold out"},
            {"退货", "Returned"}, {"已买", "Bought"},
            // 教学
            {"捏起一个饵", "Pinch a bait from the box"},
            {"铜钱不够（还差 {0} 文）", "Not enough coins ({0} short)"},
            {"放回去了，钱退给你", "Put back. Coins returned"},
            {"卖了 {0} 文", "Sold for {0} coins"},
            {"鱼篓和房间都满了，自动卖了 {0} 文", "Basket and room are full. Sold for {0} coins"},
            {"交差！+{0} 文，送你 {1}", "Delivered! +{0} coins and {1}"},
            {"交差！+{0} 文", "Delivered! +{0} coins"},
            {"收下了，还差几条", "Got it. A few more to go"},
            {"它在房间里游起来了", "It's swimming around the room now"},
            {"求好了：明天{0}", "Wished for tomorrow: {0}"},
            {"拨到{0}了", "Moved on to {0}"},
            {"先把这一步做完，再拨钟", "Finish this step first"},
            {"天快亮了，拨不动了", "Dawn is near. The clock won't turn"},
            {"池边常客", "Pondside Regular"}, {"钓鱼好手", "Skilled Angler"}, {"深水名手", "Deep-Water Master"}, {"满堂主人", "Master of a Roomful"},
            {"称号", "Title"}, {"称号升级了！", "New title!"}, {"捏一下，收起", "Pinch to roll it up"},
            {"二十三种鱼，都在这里了", "All twenty-three fish are here"},
            {"存好了，下次见", "Saved. See you next time"},
            {"地球仪：捏一下，中文 / English 切换", "Globe: pinch to switch 中文 / English"},
            {"鱼篓满了，它游进房间里了", "The basket is full — it swam into the room"},
            {"线只放到 {0} 米就到头了 —— 换长线能钓更深的鱼", "The line ran out at {0} m — a longer line reaches deeper fish"},
            {"天快亮了，收线", "Dawn is near. Reeling in"},
            {"房间满了，放进鱼篓", "Room is full. Into the basket"},
            {"订单不要它，放回鱼篓", "No order wants it. Back to the basket"},
            {"放进鱼篓了（{0} / 16）", "Into the basket ({0} / 16)"},
            {"买好了", "Bought"},
            {"{0} ×{1} 放进饵盒了", "{0} ×{1} added to the bait box"},
            {"线换长了：能抛到更深的地方", "Longer line: you can cast deeper"},
            {"线换结实了：大鱼也拉得住", "Stronger line: holds big fish"},
            {"买了夜灯：夜里看得更远", "Night lamp: see farther at night"},
            {"换上好运浮漂：稀有的鱼更爱来", "Lucky float: rare fish come more often"},
            {"告示板上是今日委托：照着钓，鱼放进订单箱就交差", "The board shows today's requests. Catch them and drop them in the order box"},
            {"告示板上的钟在走：捏一下，拨到下一个时段", "The clock on the board keeps time. Pinch it to skip ahead"},
            {"晴天娃娃：捏一下，求明天的天气（有的鱼只在某种天气出来）", "Pinch the weather doll to wish for tomorrow's weather. Some fish only come in certain weather"},
            {"在空中松手，鱼就放进房间里游着（养着的鱼会让订单多给钱）", "Let go in the air and the fish swims around your room. Fish you keep raise order rewards"},
            {"钓到的鱼都记在图鉴里：捏住书页往左拖，翻页看看", "Every catch goes in the book. Pinch a page and drag left to turn it"},
            {"明日天气", "Tomorrow"}, {"明天", "Tomorrow"}, {"想歇会儿或者退出：捏一下猫掌柜", "To rest or quit, pinch the cat"}, {"回到封面", "Back to cover"},
            {"从鱼篓里捏出一条鱼，放到秤上 —— 换成铜钱", "Take a fish from the basket and set it on the scale for coins"},
            {"货架上捏一件东西（比如虾饵），拿下来就买好了", "Take something off the shelf (shrimp bait, say). Taking it buys it"},
            {"告示板上有今日委托：再钓一条它要的鱼", "The board shows today's request. Catch the fish it asks for"},
            {"它没进订单箱 —— 再钓一条，放进订单箱才算交差", "It didn't go in the order box. Catch another and put it in the box"},
            {"它在鱼篓里 —— 捏出来，放进订单箱", "It's in the basket. Take it out and put it in the order box"},
            {"把这条鱼放进订单箱，交差", "Drop this fish in the order box to deliver"}, {"天快亮了，收完这一竿", "Dawn is near. Finish this cast"},
            {"饵回到盒里了，再捏一个", "The bait is back in the box. Pinch another one"},
            {"手伸到池子上方，松开", "Reach over the pond and let go"},
            {"手放下，等浮漂往下一沉", "Lower your hand. Wait for the float to dip"},
            {"没提住，它还会回来，等下一次往下沉", "Missed. It will come back, wait for the next dip"},
            {"沉了！在面前捏一下，往回一带", "It dipped! Pinch in front of you and tug back"},
            {"一直捏着，往回拉", "Keep pinching and pull back"},
            {"它累了，可以松手歇一下", "It is tired. Let go and rest a moment"},
            {"捏住鱼，放进鱼篓", "Pinch the fish and drop it in the basket"},
            {"手伸到池子上方松开，就抛进去了；越往里越深", "Reach over the pond and let go to cast. Deeper toward the middle"},
            {"手可以放下，等浮漂往下一沉", "Rest your hand. Wait for the float to dip"},
            {"浮漂沉了！在面前一捏，往回一带", "It dipped! Pinch in front of you and tug back"},
            {"一直捏着：往回拉收线，手送回去接着拉", "Keep pinching: pull back to reel, move forward and pull again"},
            {"线红了！停手，或者往池子那边送一送", "Line is red! Stop, or ease your hand toward the pond"},
            {"它在喘气，可以松手歇一下", "It is catching its breath. You can rest your hand"},
            {"往池子那边松手", "Let go over the pond"},
            {"线不够长", "Line too short"},
            {"捏住鱼：放进鱼篓、放上秤，或者在空中松手放生", "Pinch the fish: basket, scale, or let go in the air"},
            // 状态
            {"把手放回视野", "Keep your hands in view"},
            {"新！", "NEW!"},
            {"{0} 厘米", "{0} cm"}, {"{0} 米", "{0} m"},
            {"线断了", "The line snapped"}, {"跑了", "It got away"}, {"又回来了", "It's coming back"},
            {"房间满了", "Room is full"}, {"鱼篓满了", "Basket is full"}, {"没有对上的订单", "No order matches"},
            {"传说", "Legend"}, {"第 {0} 段", "Round {0}"},
            // 订单
            {"一条{0}", "One {0}"}, {"一条超过 {0} 厘米的鱼", "A fish over {0} cm"},
            {"一条会发光的鱼", "A glowing fish"}, {"{0}的鱼两条", "Two fish from the {0}"},
            {"一条 {0} 星以上的鱼", "A fish of {0}★ or more"}, {"奖励", "Reward"}, {"完成", "Done"}, {"订单", "Order"},
            // 结算
            {"天亮了", "Dawn breaks"}, {"今日收入", "Earned today"}, {"完成订单", "Orders done"},
            {"新收录", "New in the book"}, {"捏一下，下一天", "Pinch for the next day"},
            {"今日委托", "Today's Request"}, {"先备好", "Bring"},
            {"猫掌柜送你 {0} ×{1}", "The shopkeeper gives you {0} ×{1}"},
            {"三条传说都钓到了！", "All three legends caught!"},
            {"用了 {0} 天", "in {0} days"}, {"捏一下木牌，继续", "Pinch the sign to continue"},
            {"收集", "Collected"}, {"传说巨兽", "Legends"}, {"总收入", "Total earned"}, {"继续钓", "Keep fishing"},
            {"渊主", "Lord of the Abyss"}, {"深海老手", "Deep-sea Veteran"},
            {"熟练钓手", "Seasoned Angler"}, {"初来乍到", "Newcomer"},
            // 图鉴
            {"图鉴", "Field Book"}, {"最长", "Longest"}, {"钓到时", "Caught at"}, {"还没钓到", "Not caught yet"},
        };

        static Loc()
        {
            // 鱼名：从 Defs.FISH 自动加入
            foreach (var f in Defs.FISH) EN[f.zh] = f.en;
        }

        /// <summary>翻译字符串，支持 {0}{1} 插值</summary>
        public static string T(string zh, params object[] args)
        {
            string s = IsEn ? (EN.TryGetValue(zh, out var en) ? en : zh) : zh;
            for (int i = 0; i < args.Length; i++) s = s.Replace("{" + i + "}", args[i]?.ToString() ?? "");
            return s;
        }

        public static bool Has(string zh) => EN.ContainsKey(zh);
        public static void SetLang(bool en) { IsEn = en; }
        public static void Toggle() { IsEn = !IsEn; }
    }
}
