namespace SpireSim2.Core;

public enum CardId { None, Strike, Defend, Bash, Hologram, Thunderclap, BloodLetting, Neutralize, Venerate, FallingStar, AstralPulse, CelestialMight, CloakOfStars, CollisionCourse, KnowThyPlace, Stardust, SovereignBlade, MinionStrike, Debris, BloodWall, Breakthrough, Headbutt, IronWave, MoltenFist, PommelStrike, ShrugItOff, SwordBoomerang, Taunt, Tremble, TwinStrike, Bludgeon, Hemokinesis, Uppercut, Whirlwind, Conflagration, Impervious, NotYet, Offering, Break, BodySlam, PerfectedStrike, AshenStrike, Bully, SetupStrike, Mangle, Dismantle, EvilEye, ExpectAFight, Rage, Spite, Stomp, TearAsunder, ForgottenRitual, Anger, Armaments, BurningPact, Cinder, TrueGrit, SecondWind, FiendFire, Rampage, Thrash, PactsEnd, PrimalForce, GiantRock, Barricade, DemonForm, FeelNoPain, DarkEmbrace, Rupture, Juggernaut, Corruption, Juggling, Inflame, StoneArmor, Pyre, CrimsonMantle, Aggression, Vicious, Inferno, Havoc, Cascade, Hellraiser, Stampede, OneTwoPunch, Brand, FightMe, Dominate, BattleTrance, Colossus, Cruelty, DrumOfBattle, FlameBarrier, HowlFromBeyond, InfernalBlade, Pillage, Unrelenting, Feed, Stoke, Unmovable, UnplayableStatus }
[Flags] public enum CardTag : ushort { None, Strike }
public enum CardType { Attack, Skill, Power, Status, Curse }
public enum TargetingType { None, Enemy, AllEnemies, RandomEnemy }
public sealed class CardDefinition
{
    private readonly EffectDefinition[] effects;
    public CardId Id { get; }
    public CardTag Tags => Id is CardId.Strike or CardId.MinionStrike or CardId.PommelStrike or CardId.TwinStrike or CardId.PerfectedStrike or CardId.AshenStrike or CardId.SetupStrike ? CardTag.Strike : CardTag.None;
    public CardType Type { get; }
    public TargetingType Targeting { get; }
    public int EnergyCost { get; }
    public bool Exhaust { get; }
    public bool Retain { get; }
    public bool Innate { get; }
    public bool XCost { get; }
    public bool XCostStars { get; }
    public int StarCost { get; }
    public ReadOnlySpan<EffectDefinition> Effects => effects;
    internal CardDefinition(CardId id, CardType type, TargetingType targeting, int cost, bool exhaust, EffectDefinition[] effects, bool retain, bool innate, bool xCost, bool xStars, int stars)
    { Id=id; Type=type; Targeting=targeting; EnergyCost=cost; Exhaust=exhaust; Retain=retain; Innate=innate; XCost=xCost; XCostStars=xStars; StarCost=stars; this.effects=(EffectDefinition[])effects.Clone(); }
}
public sealed class CardDefinitionBuilder
{
    private readonly CardId id;
    private CardType type;
    private TargetingType targeting;
    private int cost, upgradedCost;
    private bool exhaust, upgradedExhaust, retain, upgradedRetain, innate, upgradedInnate, xCost, xStars;
    private int stars, upgradedStars;
    private readonly List<EffectDefinition> normal=new(), upgraded=new();
    public CardDefinitionBuilder(CardId id) { if(id==CardId.None) throw new ArgumentException(nameof(id)); this.id=id; }
    public CardDefinitionBuilder Type(CardType value) { type=value; return this; }
    public CardDefinitionBuilder Target(TargetingType value) { targeting=value; return this; }
    public CardDefinitionBuilder Cost(int value, int? upgrade=null) { if(value<0 || upgrade is <0) throw new ArgumentOutOfRangeException(nameof(value)); cost=value; upgradedCost=upgrade??value; return this; }
    public CardDefinitionBuilder Exhaust(bool value=true, bool? upgrade=null) { exhaust=value; upgradedExhaust=upgrade??value; return this; }
    private CardDefinitionBuilder Add(EffectType effect,int value,int? upgrade) { if(value<0 || upgrade is <0) throw new ArgumentOutOfRangeException(nameof(value)); normal.Add(new(effect,value)); upgraded.Add(new(effect,upgrade??value)); return this; }
    public CardDefinitionBuilder DealDamage(int value,int? upgrade=null) { if(targeting==TargetingType.None)Target(TargetingType.Enemy); return Add(EffectType.DealDamage,value,upgrade); }
    public CardDefinitionBuilder GainBlock(int value,int? upgrade=null) => Add(EffectType.GainBlock,value,upgrade);
    public CardDefinitionBuilder ApplyVulnerable(int value,int? upgrade=null) { if(targeting==TargetingType.None)Target(TargetingType.Enemy); return Add(EffectType.ApplyVulnerable,value,upgrade); }
    public CardDefinitionBuilder DrawCards(int value,int? upgrade=null) => Add(EffectType.DrawCards,value,upgrade);
    public CardDefinitionBuilder GainEnergy(int value,int? upgrade=null) => Add(EffectType.GainEnergy,value,upgrade);
    // Select up to count distinct cards, moving each immediately. Stop is optional.
    public CardDefinitionBuilder MoveSelectedCards(PileType source, PileType destination, int count=1, bool optional=false)
    {
        int route=CardSelection.Encode(source,destination,optional);
        if(count<=0) throw new ArgumentOutOfRangeException(nameof(count));
        normal.Add(new(EffectType.MoveSelectedCards,count,route));
        upgraded.Add(new(EffectType.MoveSelectedCards,count,route));
        return this;
    }
    public CardDefinitionBuilder Retain(bool value=true,bool? upgrade=null) { retain=value; upgradedRetain=upgrade??value; return this; }
    public CardDefinitionBuilder Innate(bool value=true,bool? upgrade=null) { innate=value; upgradedInnate=upgrade??value; return this; }
    public CardDefinitionBuilder StarCost(int value,int? upgrade=null) { if(value<0||upgrade is <0)throw new ArgumentOutOfRangeException(nameof(value)); stars=value; upgradedStars=upgrade??value; return this; }
    public CardDefinitionBuilder XCost(bool useStars=false) { xCost=!useStars; xStars=useStars; return this; }
    public CardDefinitionBuilder MultiHit(int damage,int hits,int? upgradedDamage=null,int? upgradedHits=null,TargetingType target=TargetingType.Enemy) {
        if(damage<0||hits<1||upgradedDamage is <0||upgradedHits is <1||target==TargetingType.None)throw new ArgumentOutOfRangeException();
        Target(target); normal.Add(new(EffectType.DamageRepeat,damage,hits)); upgraded.Add(new(EffectType.DamageRepeat,upgradedDamage??damage,upgradedHits??hits)); return this;
    }
    public CardDefinitionBuilder MultiHitX(int damage,int? upgrade=null,TargetingType target=TargetingType.Enemy) { if(target==TargetingType.None||damage<0||upgrade is <0)throw new ArgumentException(nameof(target)); Target(target); normal.Add(new(EffectType.DamageRepeat,damage,-1)); upgraded.Add(new(EffectType.DamageRepeat,upgrade??damage,-1)); return this; }
    public CardDefinitionBuilder ApplyWeak(int value,int? upgrade=null) { if(targeting==TargetingType.None)Target(TargetingType.Enemy); return Add(EffectType.ApplyWeak,value,upgrade); }
    public CardDefinitionBuilder ApplyBuff(int id,int amount,int? upgrade=null) { normal.Add(new(EffectType.ApplyBuff,amount,id)); upgraded.Add(new(EffectType.ApplyBuff,upgrade??amount,id)); return this; }
    public CardDefinitionBuilder GainStrength(int value,int? upgrade=null)=>Add(EffectType.GainStrength,value,upgrade);
    public CardDefinitionBuilder GainDexterity(int value,int? upgrade=null)=>Add(EffectType.GainDexterity,value,upgrade);
    public CardDefinitionBuilder GainStars(int value,int? upgrade=null)=>Add(EffectType.GainStars,value,upgrade);
    public CardDefinitionBuilder Heal(int value,int? upgrade=null)=>Add(EffectType.Heal,value,upgrade);
    public CardDefinitionBuilder LoseHp(int value,int? upgrade=null)=>Add(EffectType.LoseHp,value,upgrade);
    public CardDefinitionBuilder DoubleVulnerable() { if(targeting==TargetingType.None)Target(TargetingType.Enemy); return Add(EffectType.DoubleVulnerable,0,null); }
    public CardDefinitionBuilder UpgradeHand()=>Add(EffectType.UpgradeHand,0,null);
    public CardDefinitionBuilder CreateCard(CardId card,PileType pile=PileType.Hand,int count=1,bool upgraded=false) { if(card==CardId.None||count<1||count>65535||pile is not (PileType.Hand or PileType.Draw or PileType.Discard or PileType.Exhaust))throw new ArgumentException(); int packed=(int)pile|(upgraded?256:0)|(count<<16); normal.Add(new(EffectType.CreateCard,(int)card,packed)); this.upgraded.Add(new(EffectType.CreateCard,(int)card,packed)); return this; }
    public CardDefinitionBuilder AutoPlayTop(int count,int upgradedCount,int mode=0) { normal.Add(new(EffectType.AutoPlayTop,count,mode)); upgraded.Add(new(EffectType.AutoPlayTop,upgradedCount,mode)); return this; }
    public CardDefinitionBuilder Specialized(int handlerId,int value=0,int? upgradedValue=null) { normal.Add(new(EffectType.Specialized,value,handlerId)); upgraded.Add(new(EffectType.Specialized,upgradedValue??value,handlerId)); return this; }
    public (CardDefinition Normal,CardDefinition Upgraded) Build() => (new(id,type,targeting,cost,exhaust,normal.ToArray(),retain,innate,xCost,xStars,stars),new(id,type,targeting,upgradedCost,upgradedExhaust,upgraded.ToArray(),upgradedRetain,upgradedInnate,xCost,xStars,upgradedStars));
}
// Fixed attack is deliberately a placeholder enemy policy for phase 2.
public readonly record struct EnemyDefinition(int Id,int AttackDamage);
public delegate void SpecializedHandler(CombatSimulator simulator,CombatState state,EffectInstance effect);
public enum BuffStackingMode : byte { Unique, Additive, Independent }
public readonly record struct BuffDefinition(int Id, BuffStackingMode StackingMode);
public sealed class GameData
{
    private readonly Dictionary<int,(CardDefinition Normal,CardDefinition Upgraded)> cards=new();
    private readonly Dictionary<int,EnemyDefinition> enemies=new();
    private readonly Dictionary<int,CardId[]> generationPools=new(), attackPools=new();
    public ReadOnlySpan<CardId> GenerationPool(int character,bool attack)=> (attack?attackPools:generationPools).GetValueOrDefault(character) ?? Array.Empty<CardId>();
    private readonly Dictionary<int,BuffDefinition> buffs=new();
    public BuffDefinition Buff(int id)=>buffs[id];
    private readonly Dictionary<int,SpecializedHandler> specialized=new();
    internal SpecializedHandler Specialized(int id)=>specialized[id];
    private readonly Dictionary<(EntityType,int),EventDefinition> events=new();
    internal EventDefinition? EventDefinition(Entity e)=>events.GetValueOrDefault((e.Type,e.DefinitionId));
    public GameData(IEnumerable<(CardDefinition Normal,CardDefinition Upgraded)> cards,IEnumerable<EnemyDefinition> enemies,IEnumerable<EventDefinition>? eventDefinitions=null,IEnumerable<KeyValuePair<int,SpecializedHandler>>? handlers=null,IEnumerable<BuffDefinition>? buffDefinitions=null,IEnumerable<KeyValuePair<int,CardId[]>>? pools=null)
    { if(buffDefinitions!=null)foreach(var b in buffDefinitions)buffs.Add(b.Id,b); foreach(var pair in cards) { if(pair.Normal.Id!=pair.Upgraded.Id) throw new ArgumentException("Mismatched card IDs"); this.cards.Add((int)pair.Normal.Id,pair); } foreach(var e in enemies) { if(e.AttackDamage<0) throw new ArgumentException("Negative enemy attack"); this.enemies.Add(e.Id,e); } if(eventDefinitions!=null)foreach(var d in eventDefinitions)events.Add((d.EntityType,d.DefinitionId),d); if(handlers!=null)foreach(var h in handlers)specialized.Add(h.Key,h.Value); if(pools!=null)foreach(var p in pools) { var ids=(CardId[])p.Value.Clone(); if(ids.Distinct().Count()!=ids.Length)throw new ArgumentException("Duplicate generation card"); generationPools.Add(p.Key,ids); attackPools.Add(p.Key,ids.Where(id=>Card((int)id,false).Type==CardType.Attack).ToArray()); } }
    public CardDefinition Card(int id,bool upgraded) { var pair=cards[id]; return upgraded?pair.Upgraded:pair.Normal; }
    public EnemyDefinition Enemy(int id)=>enemies[id];
}
