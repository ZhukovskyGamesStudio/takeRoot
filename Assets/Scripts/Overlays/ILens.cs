// То, что включается кнопкой в ряду линз
public interface ILens {
    void SetActive(bool isActive);
    void SetFar(bool isFar);

    // Несколько раз в секунду, пока линза включена
    void Refresh();
}
