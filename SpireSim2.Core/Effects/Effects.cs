namespace SpireSim2.Core;

public enum EffectType : byte { None, DealDamage, GainBlock, ApplyVulnerable, DrawCards, GainEnergy, FinishCardPlay, BeginPlayerTurn, EndPlayerTurn, EnemyTurn, FinishEnemyTurn, MoveSelectedCards, InvokeEventHandler, ReactiveDamage, GainOwnerBlock, FirstDrawEvent, FinishPlayerTurn, DamageRepeat, ApplyWeak, GainStrength, GainDexterity, GainStars, Heal, LoseHp, CreateCard, UpgradeHand, Specialized, DoubleVulnerable, TemporaryStrength, ExhaustCard, ExhaustBatch, ModifyDamage, CopyCard, SelectUpgrade, ApplyBuff, RandomPowerDamage, AutoPlayCard, AutoPlayTop, DrawOne, PlayReservedCard, ReplayCard, NotifyCardPlayed, FinalizeReservedCard }
public readonly record struct EffectDefinition(EffectType Type, int Value, int SecondaryValue=0);
// All continuation data is value-only and belongs to the combat state.
public readonly record struct EffectInstance(EffectType Type, int SourceId, int TargetId, int Value, int SecondaryValue=0, CombatEvent Event=default);
