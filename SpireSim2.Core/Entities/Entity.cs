namespace SpireSim2.Core;

public enum EntityType : byte { None, Player, Enemy, Pet, Card, Relic, Potion, Buff, Enhancement, Modifier }
public enum PileType : byte { None, Draw, Hand, Discard, Exhaust, Play }
public struct Entity { public EntityType Type; public int DataIndex; public int DefinitionId; public int OwnerId; }
public struct CreatureState { public int MaxHp, Hp, Strength, Block, Vulnerable, Weak; }
public struct PlayerState { public int Energy, Stars, Dexterity; public int AttacksPlayedThisTurn, CardsExhaustedThisTurn, CardsExhaustedThisCombat, HpLossEventsThisTurn, HpLossEventsThisCombat; }
public struct CardState { public PileType Pile; public bool Upgraded; }
public struct OwnedState { public int Amount; }
