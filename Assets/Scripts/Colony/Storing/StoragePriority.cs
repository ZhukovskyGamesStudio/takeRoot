// Чем выше ступень, тем раньше сюда несут. Из нижних ящиков вещи перекладывают в верхние
public enum StoragePriority : byte {
    Low = 0,
    Normal = 1,
    Raised = 2,
    High = 3,
    Highest = 4
}
