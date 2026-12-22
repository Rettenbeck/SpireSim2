namespace SpireSim2.Core;

public enum CombatOutcome : byte { Ongoing, Victory, Defeat }
public enum ActionType : byte { EndTurn, PlayCard, SelectCard, FinishSelection }
public readonly record struct CombatAction(ActionType Type,int CardId=-1,int TargetId=-1);

public sealed class CombatSimulator
{
    private readonly GameData data;
    private readonly ICombatMetricSink? metrics;
    public CombatSimulator(GameData data) : this(data, null) { }
    public CombatSimulator(GameData data, ICombatMetricSink? metrics) { this.data=data??throw new ArgumentNullException(nameof(data)); this.metrics=metrics; }
    // Called only when the optional sink is present. Capture identity/definition
    // now, not later when an upgrade, transformation or lethal removal may occur.
    private void Metric(CombatState s, CombatMetricKind kind, long amount, int card=-1, int absorbed=0, int hpLoss=0) {
        CombatMetricCard? identity=s.IsAlive(card)&&s.GetEntity(card).Type==EntityType.Card
            ? new CombatMetricCard(card,(CardId)s.GetEntity(card).DefinitionId,s.Card(card).Upgraded) : null;
        metrics!.Record(new(kind,amount,identity,absorbed,hpLoss));
    }
    public void StartCombat(CombatState s) { if(s.Turn!=0 || s.EffectCount!=0 || s.Outcome!=CombatOutcome.Ongoing || !s.IsAlive(s.PlayerId)) throw new InvalidOperationException("Invalid initial state"); for(int i=0;i<s.EntityCount;i++)if(s.IsAlive(i))RegisterEntity(s,i); UpdateOutcome(s); if(s.Outcome==CombatOutcome.Ongoing) { s.PushEffect(new(EffectType.BeginPlayerTurn,s.PlayerId,-1,0)); ResolveUntilDecision(s); } }
    private static bool IsEnemy(CombatState s,int id)=>s.IsAlive(id)&&s.GetEntity(id).Type==EntityType.Enemy&&s.Creature(id).Hp>0;
    private static bool Ready(CombatState s)=>s.Outcome==CombatOutcome.Ongoing&&s.Turn>0&&s.EffectCount==0&&s.PendingDecision.Type==DecisionType.None;
    public ReadOnlySpan<CardId> GenerationPool(CombatState s,bool attack)=>data.GenerationPool(s.GetEntity(s.PlayerId).DefinitionId,attack);
    public CardDefinition GetCardDefinition(CombatState s,int id)=>Definition(s,id);
    private CardDefinition Definition(CombatState s,int id)=>data.Card(s.GetEntity(id).DefinitionId,s.Card(id).Upgraded);
    private int Cost(CombatState s,int id,CardDefinition d) { ref var a=ref s.Attributes(id); var ctx=new CalculationContext{SourceId=s.PlayerId,TargetId=-1,CardId=id,CardType=d.Type,Value=a.Exists(AttributeType.EnergyCost)?a.Get(AttributeType.EnergyCost):d.EnergyCost}; if(d.Id==CardId.Stomp)ctx.Value-=s.Player.AttacksPlayedThisTurn; Calculate(s,EventType.CalculateEnergyCost,ref ctx); return a.Exists(AttributeType.TemporaryFree)||(d.Type==CardType.Attack&&s.Attributes(s.PlayerId).GetOrDefault(AttributeType.NextFreeAttack)>0)?0:Math.Max(0,ctx.Value); }
    private bool Affordable(CombatState s,int id,CardDefinition d)=>d.Type is not (CardType.Status or CardType.Curse)&&(d.Id!=CardId.ForgottenRitual||s.Player.CardsExhaustedThisTurn>0)&&(d.XCost||Cost(s,id,d)<=s.Player.Energy)&&(d.XCostStars||d.StarCost<=s.Player.Stars);
    public bool IsLegal(CombatState s,CombatAction action) {
        if(s.PendingDecision.Type!=DecisionType.None) {
            var pd=s.PendingDecision;
            if(s.Outcome!=CombatOutcome.Ongoing||action.TargetId!=-1)return false;
            if(action.Type==ActionType.FinishSelection)return pd.Optional&&action.CardId==-1;
            return action.Type==ActionType.SelectCard&&CardSelection.CanMove(s,pd)&&s.IsAlive(action.CardId)&&s.GetEntity(action.CardId).Type==EntityType.Card&&s.Card(action.CardId).Pile==pd.SourcePile&&(!pd.Upgrade||!s.Card(action.CardId).Upgraded);
        }
        if(!Ready(s)) return false;
        if(action.Type==ActionType.EndTurn) return action.CardId==-1&&action.TargetId==-1;
        if(action.Type!=ActionType.PlayCard||!s.IsAlive(action.CardId)||s.GetEntity(action.CardId).Type!=EntityType.Card||s.Card(action.CardId).Pile!=PileType.Hand) return false;
        var d=Definition(s,action.CardId); return Affordable(s,action.CardId,d)&&(d.Targeting==TargetingType.Enemy?IsEnemy(s,action.TargetId):action.TargetId==-1);
    }
    // Returns required count, writing only the prefix that fits. No allocations.
    public int GetLegalActions(CombatState s,Span<CombatAction> destination) {
        if(s.PendingDecision.Type!=DecisionType.None) {
            if(s.Outcome!=CombatOutcome.Ongoing)return 0;
            var pd=s.PendingDecision; int count=0;
            if(CardSelection.CanMove(s,pd))foreach(int id in s.Pile(pd.SourcePile))if(!pd.Upgrade||!s.Card(id).Upgraded)Write(destination,ref count,new(ActionType.SelectCard,id));
            if(pd.Optional)Write(destination,ref count,new(ActionType.FinishSelection));
            return count;
        }
        if(!Ready(s)) return 0;
        int n=0; Write(destination,ref n,new(ActionType.EndTurn));
        foreach(int id in s.Pile(PileType.Hand)) { var d=Definition(s,id); if(!Affordable(s,id,d)) continue;
            if(d.Targeting!=TargetingType.Enemy) Write(destination,ref n,new(ActionType.PlayCard,id));
            else foreach(int i in s.EnemyIds) if(s.Creature(i).Hp>0) Write(destination,ref n,new(ActionType.PlayCard,id,i)); }
        return n;
    }
    private static void Write(Span<CombatAction> dest,ref int n,CombatAction action) { if(n<dest.Length)dest[n]=action; n++; }
    public void ApplyAction(CombatState s,CombatAction action) { BeginAction(s,action); ResolveUntilDecision(s); }
    // Separate enqueue from execution; useful for inspecting/cloning a continuation.
    public void BeginAction(CombatState s,CombatAction action) {
        if(!IsLegal(s,action)) throw new InvalidOperationException("Illegal action");
        if(s.PendingDecision.Type!=DecisionType.None) {
            var pd=s.PendingDecision;
            s.PendingDecision=default;
            if(action.Type==ActionType.SelectCard) {
                // Queue the continuation first: exhaust reactions must finish before the next selection.
                if(pd.Remaining>1)s.PushEffect(new(EffectType.MoveSelectedCards,pd.SourceEntityId,-1,pd.Remaining-1,CardSelection.Encode(pd.SourcePile,pd.DestinationPile,pd.Optional)));
                if(pd.Upgrade)s.SetUpgraded(action.CardId,true); else if(pd.DestinationPile==PileType.Exhaust)ExhaustCard(s,action.CardId); else s.MoveCard(action.CardId,pd.DestinationPile);
            }
            return;
        }
        if(action.Type==ActionType.EndTurn) { s.PushEffect(new(EffectType.EndPlayerTurn,s.PlayerId,-1,0)); return; }
        QueueCardPlay(s,action.CardId,action.TargetId,false,false);
    }
    private void QueueCardPlay(CombatState s,int id,int targetId,bool free,bool forceExhaust,bool reserved=false) {
        var d=Definition(s,id); if(d.Type is CardType.Status or CardType.Curse) { s.MoveCard(id,PileType.Discard); return; } int x=d.XCost?s.Player.Energy:d.XCostStars?s.Player.Stars:0; int paid=0; if(!free) { paid=d.XCost?x:Cost(s,id,d); s.Player.Energy-=paid; s.Player.Stars-=d.XCostStars?x:d.StarCost; } if(metrics!=null)Metric(s,free?CombatMetricKind.AutoPlay:CombatMetricKind.ChosenPlay,paid,id); s.MoveCard(id,PileType.Play); if(d.Type==CardType.Attack&&s.Attributes(s.PlayerId).GetOrDefault(AttributeType.NextFreeAttack)>0)s.Attributes(s.PlayerId).Get(AttributeType.NextFreeAttack)--;
        var exhaustContext=new CalculationContext{SourceId=s.PlayerId,TargetId=-1,CardId=id,CardType=d.Type,Value=d.Exhaust?1:0}; Calculate(s,EventType.CalculateCardExhaust,ref exhaustContext);
        int exhaust=forceExhaust||exhaustContext.Value>0?1:0;
        int replay=Math.Max(0,s.Attributes(id).GetOrDefault(AttributeType.Replay));
        if(d.Type==CardType.Attack&&s.Attributes(s.PlayerId).GetOrDefault(AttributeType.NextAttackReplay)>0) { s.Attributes(s.PlayerId).Get(AttributeType.NextAttackReplay)--; replay++; }
        if(reserved) { s.SetReservedExhaust(id,exhaust); s.PushEffect(new(EffectType.FinalizeReservedCard,id,-1,exhaust)); }
        if(reserved||replay>0) {
            if(!reserved)s.PushEffect(new(EffectType.FinalizeReservedCard,id,-1,exhaust));
            s.PushEffect(new(EffectType.ReplayCard,id,targetId,x,replay));
        } else QueueCardExecution(s,id,targetId,x,exhaust,false);
    }
    private void QueueCardExecution(CombatState s,int id,int targetId,int x,int exhaust,bool deferred) {
        var d=Definition(s,id);
        if(metrics!=null)Metric(s,CombatMetricKind.ExecutionStarted,1,id);
        s.Attributes(id).Remove(AttributeType.UnmovableActive);
        if(d.Type==CardType.Attack)s.Player.AttacksPlayedThisTurn++;
        s.PushEffect(new(deferred?EffectType.NotifyCardPlayed:EffectType.FinishCardPlay,id,-1,exhaust,s.Player.AttacksPlayedThisTurn));
        var effects=d.Effects; for(int i=effects.Length-1;i>=0;i--) { var e=effects[i]; int value=e.Value;
            int target=targetId;
            if(d.Targeting==TargetingType.AllEnemies)target=-2; else if(d.Targeting==TargetingType.RandomEnemy)target=-3;
            int secondary=e.SecondaryValue;
            if(e.Type==EffectType.DamageRepeat&&secondary==-1)secondary=x;
            if(e.Type==EffectType.AutoPlayTop&&secondary==2) { value+=x; secondary=3; }
            s.PushEffect(new(e.Type,id,target,value,secondary)); }
    }
    public void ResolveUntilDecision(CombatState s,int effectBudget=10000) { if(effectBudget<=0)throw new ArgumentOutOfRangeException(nameof(effectBudget)); while(s.EffectCount>0&&s.Outcome==CombatOutcome.Ongoing&&s.PendingDecision.Type==DecisionType.None) { if(effectBudget--==0)throw new InvalidOperationException("Effect budget exceeded"); ResolveNext(s); } }
    public bool ResolveNext(CombatState s) {
        if(s.EffectCount==0||s.Outcome!=CombatOutcome.Ongoing||s.PendingDecision.Type!=DecisionType.None)return false;
        var e=s.PopEffect();
        switch(e.Type) {
            case EffectType.MoveSelectedCards:
                var decision=CardSelection.Decode(e);
                if(CardSelection.CanMove(s,decision))s.PendingDecision=decision;
                break;
            case EffectType.SelectUpgrade:
                foreach(int candidate in s.Pile(PileType.Hand))if(!s.Card(candidate).Upgraded) { s.PendingDecision=new(DecisionType.SelectCard,e.SourceId,PileType.Hand,PileType.Hand,1,false,true); break; } break;
            case EffectType.ExhaustCard: ExhaustCard(s,e.TargetId); break;
            case EffectType.ModifyDamage: if(s.IsAlive(e.SourceId))s.Attributes(e.SourceId).GetOrAdd(AttributeType.BonusDamage)+=e.Value; break;
            case EffectType.CopyCard: CopyCard(s,e.SourceId,(PileType)e.Value); break;
            case EffectType.ExhaustBatch:
                // Snapshot the original hand into value-only continuations before reactions.
                int exhausted=0;
                foreach(int candidate in s.Pile(PileType.Hand))if(e.SecondaryValue==0||Definition(s,candidate).Type!=CardType.Attack)exhausted++;
                if(e.SecondaryValue==0)s.PushEffect(new(EffectType.DamageRepeat,e.SourceId,e.TargetId,e.Value,exhausted));
                for(int j=s.Pile(PileType.Hand).Length-1;j>=0;j--) { int candidate=s.Pile(PileType.Hand)[j]; if(e.SecondaryValue!=0&&Definition(s,candidate).Type==CardType.Attack)continue; if(e.SecondaryValue!=0)s.PushEffect(new(EffectType.GainBlock,e.SourceId,-1,e.Value)); s.PushEffect(new(EffectType.ExhaustCard,e.SourceId,candidate,0)); } break;
            case EffectType.DamageRepeat:
                if(e.SecondaryValue>0) { if(e.SecondaryValue>1)s.PushEffect(e with {SecondaryValue=e.SecondaryValue-1}); s.PushEffect(e with {Type=EffectType.DealDamage,SecondaryValue=0}); } break;
            case EffectType.DealDamage:
                if(e.TargetId==-2) { for(int k=s.EnemyIds.Length-1;k>=0;k--)if(s.Creature(s.EnemyIds[k]).Hp>0)s.PushEffect(e with {TargetId=s.EnemyIds[k]}); break; }
                if(e.TargetId==-3) { int target=RandomEnemy(s); if(target>=0)s.PushEffect(e with {TargetId=target}); break; }
                if(s.IsAlive(e.SourceId)&&s.IsAlive(e.TargetId)) Damage(s,s.GetEntity(e.SourceId).Type==EntityType.Card?s.PlayerId:e.SourceId,e.TargetId,e.Value,s.GetEntity(e.SourceId).Type==EntityType.Card?e.SourceId:-1); break;
            case EffectType.GainBlock: if(s.IsAlive(s.PlayerId))GainBlock(s,s.PlayerId,CardOverride(s,e.SourceId,AttributeType.BlockValue,e.Value),e.SourceId); break;
            case EffectType.ApplyVulnerable: case EffectType.ApplyWeak:
                if(e.TargetId==-2) { for(int k=s.EnemyIds.Length-1;k>=0;k--)if(s.Creature(s.EnemyIds[k]).Hp>0)s.PushEffect(e with {TargetId=s.EnemyIds[k]}); break; }
                int debuffTarget=e.TargetId==-3?RandomEnemy(s):e.TargetId;
                if(IsEnemy(s,debuffTarget)) { if(e.Type==EffectType.ApplyWeak)s.Creature(debuffTarget).Weak+=Math.Max(0,e.Value); else if(e.Value>0) { s.Creature(debuffTarget).Vulnerable+=e.Value; Emit(s,new(EventType.AfterVulnerableApplied,s.PlayerId,debuffTarget,e.SourceId,e.Value)); } } break;
            case EffectType.DoubleVulnerable:
                if(IsEnemy(s,e.TargetId)) { int before=s.Creature(e.TargetId).Vulnerable; s.Creature(e.TargetId).Vulnerable=(int)Math.Min(int.MaxValue,2L*before); int added=s.Creature(e.TargetId).Vulnerable-before; if(added>0)Emit(s,new(EventType.AfterVulnerableApplied,s.PlayerId,e.TargetId,e.SourceId,added)); }
                break;
            case EffectType.TemporaryStrength: if(s.IsAlive(e.TargetId)) { s.Creature(e.TargetId).Strength+=e.Value; s.Attributes(e.TargetId).GetOrAdd(AttributeType.TemporaryStrength)+=e.Value; } break;
            case EffectType.ApplyBuff: ApplyBuff(s,s.PlayerId,e.SecondaryValue,e.Value); break;
            case EffectType.RandomPowerDamage: int victim=RandomEnemy(s); if(victim>=0&&s.IsAlive(e.SourceId))Damage(s,s.GetEntity(e.SourceId).OwnerId,victim,e.Value,-1,true,true); break;
            case EffectType.GainStrength: s.Creature(s.PlayerId).Strength+=e.Value; break;
            case EffectType.GainDexterity: s.Player.Dexterity+=e.Value; break;
            case EffectType.GainStars: s.Player.Stars+=e.Value; break;
            case EffectType.Heal: ref var healed=ref s.Creature(s.PlayerId); int beforeHeal=healed.Hp; healed.Hp=(int)Math.Min(healed.MaxHp,(long)healed.Hp+Math.Max(0,e.Value)); if(metrics!=null&&healed.Hp>beforeHeal)Metric(s,CombatMetricKind.HpGained,healed.Hp-beforeHeal,e.SourceId); break;
            case EffectType.LoseHp: ref var hurt=ref s.Creature(s.PlayerId); int hpBefore=hurt.Hp; hurt.Hp=Math.Max(0,hurt.Hp-Math.Max(0,e.Value)); if(hurt.Hp<hpBefore) { if(metrics!=null)Metric(s,CombatMetricKind.OtherHpLost,hpBefore-hurt.Hp,e.SourceId); RecordHpLoss(s,e.SourceId,e.SourceId,hpBefore-hurt.Hp); } break;
            case EffectType.CreateCard:
                var pile=(PileType)(e.SecondaryValue&255); bool upgraded=(e.SecondaryValue&256)!=0; int count=(int)((uint)e.SecondaryValue>>16);
                _=data.Card(e.Value,upgraded);
                for(int i=0;i<count;i++) { int created=s.CreateCard(e.Value,pile==PileType.Hand&&s.Pile(PileType.Hand).Length>=10?PileType.Discard:pile,upgraded); RegisterEntity(s,created); } break;
            case EffectType.UpgradeHand: foreach(int upgradeId in s.Pile(PileType.Hand))s.SetUpgraded(upgradeId,true); break;
            case EffectType.Specialized: data.Specialized(e.SecondaryValue)(this,s,e); break;
            case EffectType.AutoPlayCard:
                if(s.IsAlive(e.SourceId)&&s.GetEntity(e.SourceId).Type==EntityType.Card&&(s.Card(e.SourceId).Pile is PileType.Hand or PileType.Draw or PileType.Exhaust)) {
                    var auto=Definition(s,e.SourceId); int autoTarget=auto.Targeting==TargetingType.Enemy?RandomEnemy(s):-1;
                    if(auto.Targeting!=TargetingType.Enemy||autoTarget>=0)QueueCardPlay(s,e.SourceId,autoTarget,true,e.Value!=0);
                } break;
            case EffectType.AutoPlayTop:
                if(e.SecondaryValue==3) {
                    // Reserve the entire batch before executing any selected card.
                    int start=s.EffectCount;
                    for(int i=0;i<e.Value;i++) {
                        if(s.Pile(PileType.Draw).Length==0) {
                            if(s.Pile(PileType.Discard).Length==0)break;
                            while(s.Pile(PileType.Discard).Length>0)s.MoveCard(s.Pile(PileType.Discard)[^1],PileType.Draw);
                            s.ShuffleDrawPile(); if(metrics!=null)Metric(s,CombatMetricKind.Reshuffle,1);
                        }
                        int selected=s.Pile(PileType.Draw)[^1]; s.MoveCard(selected,PileType.Play);
                        s.PushEffect(new(EffectType.FinalizeReservedCard,selected,-1,Definition(s,selected).Exhaust?1:0));
                    }
                    int end=s.EffectCount;
                    s.ReverseEffects(start,end-start);
                    for(int i=start;i<end;i++)s.PushEffect(new(EffectType.PlayReservedCard,s.Effects[i].SourceId,-1,0));
                } else if(e.Value>0&&s.Pile(PileType.Draw).Length>0) { if(e.Value>1)s.PushEffect(e with {Value=e.Value-1}); s.PushEffect(new(EffectType.AutoPlayCard,s.Pile(PileType.Draw)[^1],-1,e.SecondaryValue)); } break;
            case EffectType.PlayReservedCard:
                if(s.IsAlive(e.SourceId)&&s.Card(e.SourceId).Pile==PileType.Play) {
                    var reserved=Definition(s,e.SourceId); int target=reserved.Targeting==TargetingType.Enemy?RandomEnemy(s):-1;
                    if(reserved.Targeting!=TargetingType.Enemy||target>=0)QueueCardPlay(s,e.SourceId,target,true,false,true);
                } break;
            case EffectType.ReplayCard:
                if(s.IsAlive(e.SourceId)&&s.Card(e.SourceId).Pile==PileType.Play) {
                    if(e.SecondaryValue>0)s.PushEffect(e with {SecondaryValue=e.SecondaryValue-1});
                    int target=e.TargetId;
                    // Replay retains the original target even after death.
                    if(Definition(s,e.SourceId).Targeting!=TargetingType.Enemy||target>=0)QueueCardExecution(s,e.SourceId,target,e.Value,0,true);
                } break;
            case EffectType.NotifyCardPlayed:
                Emit(s,new(EventType.AfterCardPlayed,s.PlayerId,-1,e.SourceId,e.SecondaryValue)); break;
            case EffectType.FinalizeReservedCard:
                if(s.IsAlive(e.SourceId)&&s.Card(e.SourceId).Pile==PileType.Play) {
                    if(Definition(s,e.SourceId).Type==CardType.Power)s.MoveCard(e.SourceId,PileType.None);
                    else if(e.Value!=0)ExhaustCard(s,e.SourceId);
                    else s.MoveCard(e.SourceId,PileType.Discard);
                } break;
            case EffectType.DrawCards: Draw(s,e.Value); break;
            case EffectType.DrawOne:
                if(s.Attributes(s.PlayerId).Exists(AttributeType.NoDraw))break;
                if(e.Value>0&&s.Pile(PileType.Hand).Length<10) {
                    if(s.Pile(PileType.Draw).Length==0) { if(s.Pile(PileType.Discard).Length==0)break; while(s.Pile(PileType.Discard).Length>0)s.MoveCard(s.Pile(PileType.Discard)[^1],PileType.Draw); s.ShuffleDrawPile(); if(metrics!=null)Metric(s,CombatMetricKind.Reshuffle,1); }
                    int drawn=s.DrawTop(); if(metrics!=null)Metric(s,CombatMetricKind.CardDrawn,1,drawn); if(e.Value>1)s.PushEffect(e with {Value=e.Value-1}); Emit(s,new(EventType.AfterCardDrawn,s.PlayerId,-1,drawn,0));
                } break;
            case EffectType.GainEnergy: s.Player.Energy+=e.Value; if(metrics!=null)Metric(s,e.Value>=0?CombatMetricKind.EnergyGranted:CombatMetricKind.EnergyRemoved,Math.Abs((long)e.Value),e.SourceId); break;
            case EffectType.FinishCardPlay: if(s.IsAlive(e.SourceId)&&s.Card(e.SourceId).Pile==PileType.Play) { if(Definition(s,e.SourceId).Type==CardType.Power) { s.MoveCard(e.SourceId,PileType.None); Emit(s,new(EventType.AfterCardPlayed,s.PlayerId,-1,e.SourceId,e.SecondaryValue)); break; } if(e.Value==0) s.MoveCard(e.SourceId,PileType.Discard); Emit(s,new(EventType.AfterCardPlayed,s.PlayerId,-1,e.SourceId,e.SecondaryValue)); if(e.Value!=0)ExhaustCard(s,e.SourceId); } break;
            case EffectType.BeginPlayerTurn: s.Turn++; s.IsPlayerTurn=true; s.Attributes(s.PlayerId).Remove(AttributeType.NoDraw); s.Attributes(s.PlayerId).Remove(AttributeType.FirstBlockUsed); s.Attributes(s.PlayerId).Remove(AttributeType.NextFreeAttack); for(int j=0;j<s.EntityCount;j++)if(s.IsAlive(j)&&s.GetEntity(j).Type==EntityType.Card)s.Attributes(j).Remove(AttributeType.TemporaryFree); s.Attributes(s.PlayerId).Remove(AttributeType.NextAttackReplay); s.Player.AttacksPlayedThisTurn=0; s.Player.CardsExhaustedThisTurn=0; s.Player.HpLossEventsThisTurn=0; if(metrics!=null) { Metric(s,CombatMetricKind.EnergyExpired,s.Player.Energy); Metric(s,CombatMetricKind.EnergyGranted,3); } s.Player.Energy=3; ResetBlock(s,s.PlayerId); int innateDrawn=s.Turn==1?DrawInnate(s):0; if(s.Turn==1)s.PushEffect(new(EffectType.FirstDrawEvent,s.PlayerId,-1,0)); Emit(s,new(EventType.OnTurnStart,s.PlayerId,-1,-1,0)); Draw(s,Math.Max(0,5-innateDrawn)); break;
            case EffectType.EndPlayerTurn: s.PushEffect(new(EffectType.FinishPlayerTurn,s.PlayerId,-1,0)); Emit(s,new(EventType.OnTurnEnd,s.PlayerId,-1,-1,0)); break;
            case EffectType.FinishPlayerTurn: s.IsPlayerTurn=false; for(int i=0;i<s.Pile(PileType.Hand).Length;) { int card=s.Pile(PileType.Hand)[i]; if(Definition(s,card).Retain)i++; else s.MoveCard(card,PileType.Discard); } ExpireStrength(s,s.PlayerId); Tick(ref s.Creature(s.PlayerId)); s.PushEffect(new(EffectType.BeginPlayerTurn,s.PlayerId,-1,0)); for(int k=s.EnemyIds.Length-1;k>=0;k--)if(s.Creature(s.EnemyIds[k]).Hp>0) { int i=s.EnemyIds[k]; s.PushEffect(new(EffectType.FinishEnemyTurn,i,-1,0)); s.PushEffect(new(EffectType.EnemyTurn,i,s.PlayerId,0)); } break;
            case EffectType.EnemyTurn: if(IsEnemy(s,e.SourceId)) { ResetBlock(s,e.SourceId); Damage(s,e.SourceId,s.PlayerId,data.Enemy(s.GetEntity(e.SourceId).DefinitionId).AttackDamage); } break;
            case EffectType.FinishEnemyTurn: if(IsEnemy(s,e.SourceId)) { ExpireStrength(s,e.SourceId); Tick(ref s.Creature(e.SourceId)); Emit(s,new(EventType.OnTurnEnd,e.SourceId,-1,-1,0)); } break;
            case EffectType.FirstDrawEvent: Emit(s,new(EventType.AfterFirstDraw,s.PlayerId,-1,-1,0)); break;
            case EffectType.InvokeEventHandler: if(s.IsAlive(e.SourceId))data.EventDefinition(s.GetEntity(e.SourceId))?.Find(e.Event.Type)?.Reaction?.Invoke(this,s,e.SourceId,e.Event); break;
            case EffectType.ReactiveDamage: if(s.IsAlive(e.SourceId)&&s.IsAlive(e.TargetId))Damage(s,e.SourceId,e.TargetId,e.Value,-1,true); break;
            case EffectType.GainOwnerBlock: if(s.IsAlive(e.TargetId))GainBlock(s,e.TargetId,e.Value,-1); break;
            default: throw new InvalidOperationException($"Unsupported effect {e.Type}");
        }
        UpdateOutcome(s); return true;
    }
    private static int RandomEnemy(CombatState s) { int count=0; foreach(int i in s.EnemyIds)if(s.Creature(i).Hp>0)count++; if(count==0)return -1; int pick=s.EffectRng.NextInt(count); foreach(int i in s.EnemyIds)if(s.Creature(i).Hp>0&&pick--==0)return i; return -1; }
    private int DrawInnate(CombatState s) { int count=0; for(int i=s.Pile(PileType.Draw).Length-1;i>=0&&s.Pile(PileType.Hand).Length<10;i--) { int card=s.Pile(PileType.Draw)[i]; if(Definition(s,card).Innate) { s.MoveCard(card,PileType.Hand); if(metrics!=null)Metric(s,CombatMetricKind.CardDrawn,1,card); count++; } } return count; }
    private static void Tick(ref CreatureState c) { c.Weak=Math.Max(0,c.Weak-1); c.Vulnerable=Math.Max(0,c.Vulnerable-1); }
    private void Draw(CombatState s,int count) { if(s.Attributes(s.PlayerId).Exists(AttributeType.NoDraw))return; if(s.Subscribers(EventType.AfterCardDrawn).Length>0) { if(count>0)s.PushEffect(new(EffectType.DrawOne,s.PlayerId,-1,count)); return; }  for(int i=0;i<count&&s.Pile(PileType.Hand).Length<10;i++) { if(s.Pile(PileType.Draw).Length==0) { if(s.Pile(PileType.Discard).Length==0)break; while(s.Pile(PileType.Discard).Length>0)s.MoveCard(s.Pile(PileType.Discard)[^1],PileType.Draw); s.ShuffleDrawPile(); if(metrics!=null)Metric(s,CombatMetricKind.Reshuffle,1); } int drawn=s.DrawTop(); if(metrics!=null)Metric(s,CombatMetricKind.CardDrawn,1,drawn); } }
    public static int CalculateDamage(in CreatureState source,in CreatureState target,int baseDamage) { long value=Math.Max(0L,(long)baseDamage+source.Strength); long numerator=value*(source.Weak>0?3:4)*(target.Vulnerable>0?3:2); return (int)Math.Min(int.MaxValue,numerator/8); }
    private static int CardOverride(CombatState s,int id,AttributeType type,int value)=>s.IsAlive(id)&&s.GetEntity(id).Type==EntityType.Card?s.Attributes(id).GetOrDefault(type,value):value;
    private void Damage(CombatState s,int source,int target,int amount,int card=-1,bool reactive=false,bool emitDamageEvent=false) {
        bool attack=!reactive&&(card<0||Definition(s,card).Type==CardType.Attack);
        int damage=reactive?Math.Max(0,amount):DamageValue(s,source,target,card,CardOverride(s,card,AttributeType.AttackDamage,amount));
        int loss, absorbed; bool fatal;
        { ref var c=ref s.Creature(target); absorbed=Math.Min(Math.Max(0,c.Block),damage); c.Block-=absorbed; loss=Math.Min(c.Hp,damage-absorbed); c.Hp-=loss; fatal=c.Hp==0; }
        if(metrics!=null) {
            if(target==s.PlayerId)Metric(s,CombatMetricKind.IncomingDamage,damage,card,absorbed,loss);
            else if(source==s.PlayerId&&s.GetEntity(target).Type==EntityType.Enemy)Metric(s,CombatMetricKind.OutgoingDamage,damage,card,absorbed,loss);
        }
        if(target==s.PlayerId&&loss>0)RecordHpLoss(s,source,card,loss);
        if(fatal&&target!=s.PlayerId) ResolveFatalDamage(s,source,target,card,attack);
        if(!reactive||emitDamageEvent)Emit(s,new(EventType.AfterDamageApplied,source,target,card,loss,attack));
    }
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private void ResolveFatalDamage(CombatState s,int source,int target,int card,bool attack) {
            if(card>=0) { int bonus=s.Attributes(card).GetOrDefault(AttributeType.FatalMaxHp); if(bonus>0) { s.Creature(s.PlayerId).MaxHp+=bonus; s.Creature(s.PlayerId).Hp+=bonus; if(metrics!=null)Metric(s,CombatMetricKind.HpGained,bonus,card); } }
            // Resolve confirmed fatal retaliation before deleting the owner and checking outcome.
            // This is deliberately not a general drain of queued reactions.
            if(attack&&source!=target&&s.IsAlive(source)) {
                var retaliation=new CalculationContext{SourceId=source,TargetId=target,CardId=card};
                Calculate(s,EventType.CalculateFatalRetaliation,ref retaliation);
                if(retaliation.Value>0)Damage(s,target,source,retaliation.Value,-1,true);
            }
            s.DeleteEntity(target);
    }
    private static void RecordHpLoss(CombatState s,int source,int card,int loss) { s.Player.HpLossEventsThisTurn++; s.Player.HpLossEventsThisCombat++; Emit(s,new(EventType.AfterHpLost,source,s.PlayerId,card,loss)); }
    private void ResetBlock(CombatState s,int owner) { int block=s.Creature(owner).Block; var ctx=new CalculationContext{SourceId=owner,TargetId=owner,CardId=-1,Value=block}; Calculate(s,EventType.CalculateBlockReset,ref ctx); int expired=Math.Clamp(ctx.Value,0,block); s.Creature(owner).Block-=expired; if(metrics!=null&&owner==s.PlayerId)Metric(s,CombatMetricKind.BlockExpired,expired); }
    private static void ExpireStrength(CombatState s,int id) { ref var a=ref s.Attributes(id); s.Creature(id).Strength-=a.GetOrDefault(AttributeType.TemporaryStrength); a.Remove(AttributeType.TemporaryStrength); }
    private void GainBlock(CombatState s,int target,int amount,int card) { var ctx=new CalculationContext{SourceId=target,TargetId=target,CardId=card,Value=amount+(card>=0&&target==s.PlayerId?s.Player.Dexterity:0)}; Calculate(s,EventType.CalculateBlock,ref ctx); int gained=Math.Max(0,ctx.Value); if(gained>0&&ctx.ConsumeBlockCharge) { s.Attributes(target).GetOrAdd(AttributeType.FirstBlockUsed)++; s.Attributes(card).GetOrAdd(AttributeType.UnmovableActive)=1; } s.Creature(target).Block+=gained; if(metrics!=null&&target==s.PlayerId)Metric(s,CombatMetricKind.BlockGained,gained,card); if(gained>0)Emit(s,new(EventType.AfterBlockGained,target,target,card,gained)); }
    private int DamageValue(CombatState s,int source,int target,int card,int amount) {
        if(card>=0)amount+=s.Attributes(card).GetOrDefault(AttributeType.BonusDamage);
        CreatureState neutral=default; var victim=target>=0?s.Creature(target):neutral;
        int value; if(victim.Vulnerable>0) { var bonus=new CalculationContext{SourceId=source,TargetId=target,CardId=card,Value=150}; Calculate(s,EventType.CalculateVulnerableBonus,ref bonus); long raw=Math.Max(0L,(long)amount+s.Creature(source).Strength); value=(int)Math.Min(int.MaxValue,raw*(s.Creature(source).Weak>0?3:4)*bonus.Value/400); } else value=CalculateDamage(in s.Creature(source),in victim,amount);
        var ctx=new CalculationContext{SourceId=source,TargetId=target,CardId=card,Value=value};
        Calculate(s,EventType.CalculateDamage,ref ctx); return Math.Max(0,ctx.Value);
    }
    public int PreviewAttackDamage(CombatState s,int card) {
        var d=Definition(s,card); int amount=0;
        foreach(var effect in d.Effects) {
            if(effect.Type is EffectType.DealDamage or EffectType.DamageRepeat) { amount=effect.Value; break; }
            if(effect.Type!=EffectType.Specialized)continue;
            switch(effect.SecondaryValue) {
                case 100: amount=s.Creature(s.PlayerId).Block; break;
                case 101: int count=0; for(int i=0;i<s.EntityCount;i++)if(s.IsAlive(i)&&s.GetEntity(i).Type==EntityType.Card&&s.Card(i).Pile!=PileType.None&&(Definition(s,i).Tags&CardTag.Strike)!=0)count++; amount=6+effect.Value*count; break;
                case 102: amount=6+effect.Value*s.Pile(PileType.Exhaust).Length; break;
                case 103: amount=4; break;
                case 106: case 112: case 205: case 206: amount=effect.Value; break;
                case 110: amount=5; break;
                default: continue;
            } break;
        }
        if(s.Attributes(card).Exists(AttributeType.AttackDamage))amount=s.Attributes(card).Get(AttributeType.AttackDamage);
        return DamageValue(s,s.PlayerId,-1,card,amount);
    }
    public void ExhaustCard(CombatState s,int id) { if(!s.IsAlive(id)||s.Card(id).Pile==PileType.Exhaust)return; RegisterEntity(s,id); s.MoveCard(id,PileType.Exhaust); Emit(s,new(EventType.AfterCardExhausted,s.PlayerId,-1,id,0)); }
    public int CopyCard(CombatState s,int id,PileType pile) { if(pile==PileType.Hand&&s.Pile(PileType.Hand).Length>=10)pile=PileType.Discard; var original=s.GetEntity(id); int copy=s.CreateCard(original.DefinitionId,pile,s.Card(id).Upgraded); s.Attributes(copy).CopyFrom(in s.Attributes(id)); s.Attributes(copy).Remove(AttributeType.UnmovableActive); RegisterEntity(s,copy); int limit=copy; for(int i=0;i<limit;i++)if(s.IsAlive(i)) { var child=s.GetEntity(i); if(child.OwnerId==id&&child.Type is EntityType.Enhancement or EntityType.Modifier) { int cloned=CreateOwned(s,child.Type,child.DefinitionId,copy,s.Owned(i).Amount); s.Attributes(cloned).CopyFrom(in s.Attributes(i)); } } return copy; }
    public void TransformCard(CombatState s,int id,CardId definition,bool upgraded=false) { _=data.Card((int)definition,upgraded); if(s.Card(id).Pile==PileType.Play)throw new InvalidOperationException("Transformation requires a stable combat state"); for(int i=0;i<s.EntityCount;i++)if(s.IsAlive(i)&&s.GetEntity(i).OwnerId==id)s.DeleteEntity(i); s.ChangeCardDefinition(id,(int)definition,upgraded); RegisterEntity(s,id); }
    public void RegisterEntity(CombatState s,int id) { var d=data.EventDefinition(s.GetEntity(id)); if(d!=null)foreach(var b in d.Bindings)s.Subscribe(b.Type,id); }
    public int CreateOwned(CombatState s,EntityType type,int definition,int owner,int amount=0) { int id=s.CreateOwned(type,definition,owner,amount); RegisterEntity(s,id); return id; }
    public int FindBuff(CombatState s,int owner,int definition) { for(int i=0;i<s.EntityCount;i++)if(s.IsAlive(i)) { var e=s.GetEntity(i); if(e.Type==EntityType.Buff&&e.OwnerId==owner&&e.DefinitionId==definition)return i; } return -1; }
    public int ApplyBuff(CombatState s,int owner,int definition,int amount) { _=s.Creature(owner); if(amount<=0)throw new ArgumentOutOfRangeException(nameof(amount)); var mode=data.Buff(definition).StackingMode; int id=mode==BuffStackingMode.Independent?-1:FindBuff(s,owner,definition); if(id<0)return CreateOwned(s,EntityType.Buff,definition,owner,amount); if(mode==BuffStackingMode.Additive)s.Owned(id).Amount=checked(s.Owned(id).Amount+amount); return id; }
    public void ReduceBuff(CombatState s,int id,int amount) { if(s.GetEntity(id).Type!=EntityType.Buff||amount<=0)throw new ArgumentException(); if(s.Owned(id).Amount<=amount)s.DeleteEntity(id); else s.Owned(id).Amount-=amount; }
    public void Enqueue(CombatState s,EffectInstance effect)=>s.PushEffect(effect);
    private void Calculate(CombatState s,EventType type,ref CalculationContext ctx) { foreach(int id in s.Subscribers(type))if(s.IsAlive(id)) { var handler=data.EventDefinition(s.GetEntity(id))?.Find(type)?.Calculation; if(handler!=null)handler(s,id,ref ctx); } }
    private static void Emit(CombatState s,CombatEvent evt) { var ids=s.Subscribers(evt.Type); for(int i=ids.Length-1;i>=0;i--)s.PushEffect(new(EffectType.InvokeEventHandler,ids[i],-1,0,0,evt)); }
    private void UpdateOutcome(CombatState s) { if(!s.IsAlive(s.PlayerId)||s.Creature(s.PlayerId).Hp<=0)s.Outcome=CombatOutcome.Defeat; else { foreach(int i in s.EnemyIds)if(s.Creature(i).Hp>0)return; s.Outcome=CombatOutcome.Victory; } // Terminal states have no pending effects or cards in play.
        while(s.Pile(PileType.Play).Length>0) { int id=s.Pile(PileType.Play)[^1]; bool exhaust=false; foreach(var e in s.Effects)if((e.Type==EffectType.FinishCardPlay||e.Type==EffectType.FinalizeReservedCard)&&e.SourceId==id)exhaust=e.Value!=0; s.MoveCard(id,Definition(s,id).Type==CardType.Power?PileType.None:exhaust?PileType.Exhaust:PileType.Discard); } s.ClearEffects(); s.PendingDecision=default; }
}
