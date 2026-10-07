namespace CleanArchitecture.Domain.Constants.Enums;

public enum BlockType { Only20, Only40, Mixed }
public enum ContainerType { Dry, Reefer, OpenTop, FlatRack, Bunker, Ventilated, Specialized }
public enum ContainerSize { Feet20 = 20, Feet40 = 40 }
public enum ContainerGrade { A, B, C, D }
public enum ContainerCondition { Normal, Damaged, Dented, Bent, Leaking, Unserviceable }
public enum StayStatus { GatedIn, InYard, Released }
public enum TransportKind { Truck, Train, Vessel, Barge, Other }
