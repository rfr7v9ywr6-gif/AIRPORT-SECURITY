using System.Linq;

namespace AirportSecurity
{
    /// <summary>
    /// 乗客を作る。タイプを選び、そのタイプの荷物（検査データ）を持たせ、タイプに応じて申告書を書かせる。
    /// 名前・出発地・見た目はタイプと関係なく選ぶ。
    /// </summary>
    public static class PassengerGenerator
    {
        static int counter;
        public static void ResetCounter() => counter = 0;

        public static PassengerData Generate(PassengerCatalog cat, System.Random rng, PassengerType? forceType = null,
            System.Collections.Generic.List<MissionData.TypeWeight> weights = null, int maxDifficulty = 5)
        {
            for (int attempt = 0; attempt < 20; attempt++)
            {
                var def = forceType.HasValue ? cat.Find(forceType.Value) : PickType(cat, rng, weights);
                var options = def.templates.Where(t => t != null && t.difficulty <= maxDifficulty).ToList();
                if (options.Count == 0) { if (forceType.HasValue) options = def.templates; else continue; }
                return Create(cat, def, options[rng.Next(options.Count)], rng);
            }
            // どのタイプも難易度に合わなければ、いちばん易しい荷物にする
            var any = cat.types[0];
            return Create(cat, any, any.templates.OrderBy(t => t.difficulty).First(), rng);
        }

        static PassengerCatalog.TypeDef PickType(PassengerCatalog cat, System.Random rng, System.Collections.Generic.List<MissionData.TypeWeight> weights)
        {
            if (weights == null || weights.Count == 0) return cat.PickType(rng);
            float total = weights.Sum(w => w.weight);
            double r = rng.NextDouble() * total;
            foreach (var w in weights) { r -= w.weight; if (r <= 0) return cat.Find(w.type) ?? cat.PickType(rng); }
            return cat.Find(weights[0].type) ?? cat.PickType(rng);
        }

        public static PassengerData Create(PassengerCatalog cat, PassengerCatalog.TypeDef def, BaggageTemplate template, System.Random rng)
        {
            var p = new PassengerData
            {
                Id = $"PA-{++counter:000}",
                Name = cat.names.Count > 0 ? cat.names[rng.Next(cat.names.Count)] : "乗客",
                Origin = cat.origins.Count > 0 ? cat.origins[rng.Next(cat.origins.Count)] : "海外",
                Destination = cat.destination,
                Purpose = def.purposes.Count > 0 ? def.purposes[rng.Next(def.purposes.Count)] : "観光",
                Type = def.type,
                Honesty = def.honesty,
                WalkSpeed = def.walkSpeed,
                MetalOnBody = rng.NextDouble() < cat.metalOnBodyChance,
                AppearanceSeed = rng.Next(),
            };
            p.Bag = BaggageGenerator.Generate(template, rng.Next());
            p.Bag.Owner = p.Name;
            p.Bag.Passenger = p;
            // 書類（旅券・搭乗券）と渡航情報。乱数の流れを変えないよう、見た目の番号から作る
            Documents.Fill(p, new System.Random(p.AppearanceSeed));
            p.Bag.FlightNo = p.FlightNo;
            FillForm(p, rng);
            return p;
        }

        /// <summary>申告書を書く（正直な乗客は事実どおり、そうでない乗客は書き方が変わる）</summary>
        public static void FillForm(PassengerData p, System.Random rng)
        {
            bool food = p.Has(DeclareGroup.FoodAnimalPlant), cash = p.Has(DeclareGroup.CashValuables), ng = p.Has(DeclareGroup.Prohibited);
            var f = p.Form;
            f.Contents = p.Bag.Declaration;
            switch (p.Honesty)
            {
                case Honesty.Honest:
                    f.FoodAnimalPlant = food; f.CashValuables = cash; f.Prohibited = ng;
                    break;
                case Honesty.Unaware:
                    // 規則を知らないため、食品と禁止品は申告しない
                    f.FoodAnimalPlant = false; f.CashValuables = cash; f.Prohibited = false;
                    break;
                case Honesty.Forgetful:
                    {
                        f.FoodAnimalPlant = food; f.CashValuables = cash; f.Prohibited = ng;
                        // 持っている物のうち1つを申告し忘れる
                        var groups = new[] { DeclareGroup.FoodAnimalPlant, DeclareGroup.CashValuables, DeclareGroup.Prohibited }.Where(p.Has).ToArray();
                        if (groups.Length > 0)
                        {
                            var g = groups[rng.Next(groups.Length)];
                            if (g == DeclareGroup.FoodAnimalPlant) f.FoodAnimalPlant = false;
                            if (g == DeclareGroup.CashValuables) f.CashValuables = false;
                            if (g == DeclareGroup.Prohibited) f.Prohibited = false;
                        }
                        break;
                    }
                case Honesty.Smuggler:
                    f.FoodAnimalPlant = false; f.CashValuables = false; f.Prohibited = false;
                    break;
            }
            // 申告した物は申告内容にも書く
            var declaredNames = p.Bag.Items.Select(x => x.item).Where(i => i != null && i.IsViolation && p.IsDeclared(i)).Select(i => i.displayName).Distinct().ToList();
            if (declaredNames.Count > 0) f.Contents += "／" + string.Join("・", declaredNames);
        }
    }
}
