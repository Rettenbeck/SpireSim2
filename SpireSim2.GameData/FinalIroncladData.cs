using SpireSim2.Core;
namespace SpireSim2.GameData;
public static class FinalIroncladData {
    public static IEnumerable<(CardDefinition Normal,CardDefinition Upgraded)> Cards() {
        yield return new CardDefinitionBuilder(CardId.BattleTrance).Type(CardType.Skill).Cost(0).DrawCards(3,4).Specialized(400).Build();
        yield return new CardDefinitionBuilder(CardId.Colossus).Type(CardType.Skill).Cost(1).GainBlock(4,7).ApplyBuff((int)BuffId.Colossus,1).Build();
        yield return new CardDefinitionBuilder(CardId.Cruelty).Type(CardType.Power).Cost(1).ApplyBuff((int)BuffId.Cruelty,25,50).Build();
        yield return new CardDefinitionBuilder(CardId.DrumOfBattle).Type(CardType.Skill).Cost(1).DrawCards(2).Build();
        yield return new CardDefinitionBuilder(CardId.FlameBarrier).Type(CardType.Skill).Cost(2).GainBlock(12,16).ApplyBuff((int)BuffId.FlameBarrier,4,6).Build();
        yield return new CardDefinitionBuilder(CardId.HowlFromBeyond).Type(CardType.Attack).Cost(3).Target(TargetingType.AllEnemies).DealDamage(18,24).Build();
        yield return new CardDefinitionBuilder(CardId.InfernalBlade).Type(CardType.Skill).Cost(1,0).Specialized(401).Exhaust().Build();
        yield return new CardDefinitionBuilder(CardId.Pillage).Type(CardType.Attack).Cost(1).DealDamage(6,9).Specialized(402).Build();
        yield return new CardDefinitionBuilder(CardId.Unrelenting).Type(CardType.Attack).Cost(2).DealDamage(14,20).Specialized(403).Build();
        yield return new CardDefinitionBuilder(CardId.Feed).Type(CardType.Attack).Cost(1).Target(TargetingType.Enemy).Specialized(404,3,4).DealDamage(10,12).Exhaust().Build();
        yield return new CardDefinitionBuilder(CardId.Stoke).Type(CardType.Skill).Cost(1).Specialized(405,0,1).Build();
        yield return new CardDefinitionBuilder(CardId.Unmovable).Type(CardType.Power).Cost(2,1).ApplyBuff((int)BuffId.Unmovable,1).Build();
        yield return new CardDefinitionBuilder(CardId.UnplayableStatus).Type(CardType.Status).Cost(0).Build();
    }
    public static IEnumerable<KeyValuePair<int,SpecializedHandler>> Handlers() {
        yield return new(400,(sim,s,e)=>s.Attributes(s.PlayerId).GetOrAdd(AttributeType.NoDraw)=1);
        yield return new(401,(sim,s,e)=>Generate(sim,s,true,false));
        yield return new(402,Pillage);
        yield return new(403,(sim,s,e)=>s.Attributes(s.PlayerId).GetOrAdd(AttributeType.NextFreeAttack)++);
        yield return new(404,(sim,s,e)=>s.Attributes(e.SourceId).GetOrAdd(AttributeType.FatalMaxHp)=e.Value);
        yield return new(405,Stoke);
        yield return new(406,(sim,s,e)=>Generate(sim,s,false,e.Value!=0));
    }
    private static void Generate(CombatSimulator sim,CombatState s,bool attack,bool upgraded) {
        var choices=sim.GenerationPool(s,attack); if(choices.IsEmpty)return; int id=s.CreateCard((int)choices[s.EffectRng.NextInt(choices.Length)],s.Pile(PileType.Hand).Length<10?PileType.Hand:PileType.Discard,upgraded); sim.RegisterEntity(s,id); if(attack)s.Attributes(id).GetOrAdd(AttributeType.TemporaryFree)=1;
    }
    private static void Stoke(CombatSimulator sim,CombatState s,EffectInstance e) {
        var hand=s.Pile(PileType.Hand); for(int i=0;i<hand.Length;i++)sim.Enqueue(s,new(EffectType.Specialized,e.SourceId,-1,e.Value,406));
        for(int i=hand.Length-1;i>=0;i--)sim.Enqueue(s,new(EffectType.ExhaustCard,e.SourceId,hand[i],0));
    }
    private static void Pillage(CombatSimulator sim,CombatState s,EffectInstance e) {
        if(s.Attributes(s.PlayerId).Exists(AttributeType.NoDraw)||s.Pile(PileType.Hand).Length>=10)return;
        if(s.Pile(PileType.Draw).Length==0) { if(s.Pile(PileType.Discard).Length==0)return; while(s.Pile(PileType.Discard).Length>0)s.MoveCard(s.Pile(PileType.Discard)[^1],PileType.Draw); s.ShuffleDrawPile(); }
        if(sim.GetCardDefinition(s,s.Pile(PileType.Draw)[^1]).Type==CardType.Attack)sim.Enqueue(s,e);
        sim.Enqueue(s,new(EffectType.DrawCards,e.SourceId,-1,1));
    }
    public static EventDefinition[] Events()=>new EventDefinition[] {
        new(EntityType.Buff,(int)BuffId.Colossus,new EventBinding(EventType.CalculateDamage,Colossus),new EventBinding(EventType.OnTurnStart,Expire)),
        new(EntityType.Buff,(int)BuffId.Cruelty,new EventBinding(EventType.CalculateVulnerableBonus,Cruelty)),
        new(EntityType.Buff,(int)BuffId.FlameBarrier,new EventBinding(EventType.AfterDamageApplied,EventData.Thorns),new EventBinding(EventType.CalculateFatalRetaliation,EventData.FatalThorns),new EventBinding(EventType.OnTurnStart,Expire)),
        new(EntityType.Buff,(int)BuffId.Unmovable,new EventBinding(EventType.CalculateBlock,Unmovable)),
        new(EntityType.Card,(int)CardId.DrumOfBattle,new EventBinding(EventType.AfterCardExhausted,Drum)),
        new(EntityType.Card,(int)CardId.HowlFromBeyond,new EventBinding(EventType.OnTurnEnd,Howl))
    };
    private static void Colossus(CombatState s,int id,ref CalculationContext c) { if(c.TargetId==s.PlayerId&&s.IsAlive(c.SourceId)&&s.GetEntity(c.SourceId).Type==EntityType.Enemy&&s.Creature(c.SourceId).Vulnerable>0)c.Value/=2; }
    private static void Cruelty(CombatState s,int id,ref CalculationContext c) { if(c.SourceId==s.GetEntity(id).OwnerId)c.Value+=s.Owned(id).Amount; }
    private static void Unmovable(CombatState s,int id,ref CalculationContext c) { if(c.TargetId!=s.GetEntity(id).OwnerId||c.CardId<0||s.Card(c.CardId).Pile!=PileType.Play||s.GetEntity(c.CardId).DefinitionId==(int)CardId.Rage)return; bool active=s.Attributes(c.CardId).Exists(AttributeType.UnmovableActive); if(active||s.Attributes(c.TargetId).GetOrDefault(AttributeType.FirstBlockUsed)<s.Owned(id).Amount) { c.Value=(int)Math.Min(int.MaxValue,2L*c.Value); c.ConsumeBlockCharge=!active; } }
    private static void Expire(CombatSimulator sim,CombatState s,int id,CombatEvent e) { if(e.SourceId==s.PlayerId)s.DeleteEntity(id); }
    private static void Drum(CombatSimulator sim,CombatState s,int id,CombatEvent e) { if(e.CardId==id)sim.Enqueue(s,new(EffectType.GainEnergy,id,-1,s.Card(id).Upgraded?3:2)); }
    private static void Howl(CombatSimulator sim,CombatState s,int id,CombatEvent e) { if(e.SourceId==s.PlayerId&&s.Card(id).Pile==PileType.Exhaust)sim.Enqueue(s,new(EffectType.AutoPlayCard,id,-1,0)); }
}
