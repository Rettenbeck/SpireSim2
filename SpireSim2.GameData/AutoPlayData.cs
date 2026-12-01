using SpireSim2.Core;
namespace SpireSim2.GameData;
public static class AutoPlayData
{
    public static IEnumerable<(CardDefinition Normal,CardDefinition Upgraded)> Cards() {
        yield return new CardDefinitionBuilder(CardId.Brand).Type(CardType.Skill).Cost(0).LoseHp(1).MoveSelectedCards(PileType.Hand,PileType.Exhaust).GainStrength(1,2).Build();
        yield return new CardDefinitionBuilder(CardId.FightMe).Type(CardType.Attack).Cost(2).MultiHit(5,2,6,2).GainStrength(3,4).Specialized(304).Build();
        yield return new CardDefinitionBuilder(CardId.Dominate).Type(CardType.Skill).Cost(1).ApplyVulnerable(1,2).Specialized(305).Exhaust().Build();
        yield return new CardDefinitionBuilder(CardId.OneTwoPunch).Type(CardType.Skill).Cost(1).Specialized(303,1,2).Build();
        yield return new CardDefinitionBuilder(CardId.Havoc).Type(CardType.Skill).Cost(1,0).AutoPlayTop(1,1,1).Build();
        yield return new CardDefinitionBuilder(CardId.Cascade).Type(CardType.Skill).Cost(0).XCost().AutoPlayTop(0,1,2).Build();
        yield return new CardDefinitionBuilder(CardId.Hellraiser).Type(CardType.Power).Cost(2,1).ApplyBuff((int)BuffId.Hellraiser,1).Build();
        yield return new CardDefinitionBuilder(CardId.Stampede).Type(CardType.Power).Cost(2,1).ApplyBuff((int)BuffId.Stampede,1).Build();
    }
    public static IEnumerable<KeyValuePair<int,SpecializedHandler>> Handlers() {
        yield return new(300,StackMantle); yield return new(301,StackInferno); yield return new(302,StampedeOne); yield return new(303,NextReplay); yield return new(304,FightMe); yield return new(305,Dominate);
    }
    private static void FightMe(CombatSimulator sim,CombatState s,EffectInstance e) { if(s.IsAlive(e.TargetId))s.Creature(e.TargetId).Strength++; }
    private static void Dominate(CombatSimulator sim,CombatState s,EffectInstance e) { if(s.IsAlive(e.TargetId))s.Creature(s.PlayerId).Strength+=s.Creature(e.TargetId).Vulnerable; }
    private static void NextReplay(CombatSimulator sim,CombatState s,EffectInstance e)=>s.Attributes(s.PlayerId).GetOrAdd(AttributeType.NextAttackReplay)+=e.Value;
    private static void StackMantle(CombatSimulator sim,CombatState s,EffectInstance e)=>Stack(sim,s,e,BuffId.CrimsonMantle);
    private static void StackInferno(CombatSimulator sim,CombatState s,EffectInstance e)=>Stack(sim,s,e,BuffId.Inferno);
    private static void Stack(CombatSimulator sim,CombatState s,EffectInstance e,BuffId buff) {
        int old=sim.FindBuff(s,s.PlayerId,(int)buff); int previous=old<0?0:Math.Max(1,s.Attributes(old).GetOrDefault(AttributeType.HpLossPerTurn));
        int id=sim.ApplyBuff(s,s.PlayerId,(int)buff,e.Value); s.Attributes(id).GetOrAdd(AttributeType.HpLossPerTurn)=previous+1;
    }
    public static EventDefinition[] Events()=>new EventDefinition[] {
        new(EntityType.Buff,(int)BuffId.Hellraiser,new EventBinding(EventType.AfterCardDrawn,Hellraiser)),
        new(EntityType.Buff,(int)BuffId.Stampede,new EventBinding(EventType.OnTurnEnd,Stampede))
    };
    private static void Hellraiser(CombatSimulator sim,CombatState s,int id,CombatEvent e) {
        if(e.SourceId==s.GetEntity(id).OwnerId&&s.IsAlive(e.CardId)&&(sim.GetCardDefinition(s,e.CardId).Tags&CardTag.Strike)!=0)sim.Enqueue(s,new(EffectType.AutoPlayCard,e.CardId,-1,0));
    }
    private static void Stampede(CombatSimulator sim,CombatState s,int id,CombatEvent e) {
        if(e.SourceId!=s.GetEntity(id).OwnerId)return;
        // Each activation selects at resolution time, after earlier automatic plays.
        for(int i=0;i<s.Owned(id).Amount;i++)sim.Enqueue(s,new(EffectType.Specialized,id,-1,0,302));
    }
    private static void StampedeOne(CombatSimulator sim,CombatState s,EffectInstance e) {
        int count=0; foreach(int card in s.Pile(PileType.Hand))if(sim.GetCardDefinition(s,card).Type==CardType.Attack)count++;
        if(count==0)return; int pick=s.EffectRng.NextInt(count);
        foreach(int card in s.Pile(PileType.Hand))if(sim.GetCardDefinition(s,card).Type==CardType.Attack&&pick--==0) { sim.Enqueue(s,new(EffectType.AutoPlayCard,card,-1,0)); return; }
    }
}
