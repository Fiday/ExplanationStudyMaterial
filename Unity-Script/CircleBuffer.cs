namespace DefaultNamespace
{
    public class CircleBuffer<T>
    {
        private T[] buffer;
        private int currentIndex = 0;
        public int Length { get; private set; }

        public CircleBuffer(int length)
        {
            Length = length;
            buffer = new T[length];
        }

        public void Add(T item)
        {
            if (Length == 0) return;
            buffer[currentIndex] = item;
            currentIndex = (currentIndex + 1) % Length;
        }

        public T[] ToArray()
        {
            T[] result = new T[Length];
            for (int i = 0; i < Length; i++)
            {
                result[i] = buffer[(currentIndex + i) % Length];
            }

            return result;
        }
        
        public void Clear()
        {
            buffer = new T[Length];
            currentIndex = 0;
        }
        
        public T this[int index]
        {
            get
            {
                if (index < 0 || index >= Length)
                    throw new System.IndexOutOfRangeException("Index out of range");
                return buffer[(currentIndex + index) % Length];
            }
            set
            {
                if (index < 0 || index >= Length)
                    throw new System.IndexOutOfRangeException("Index out of range");
                buffer[(currentIndex + index) % Length] = value;
            }
        }
        
        public bool IsFull()
        {
            return buffer[Length - 1] != null;
        }
        
        public int Count()
        {
            int count = 0;
            foreach (var item in buffer)
            {
                if (item != null) count++;
            }
            return count;
        }
        
        public override string ToString()
        {
            return string.Join(", ", ToArray());
        }
        
        public T Average()
        {
            dynamic sum = default(T);
            int count = 0;
            foreach (var item in buffer)
            {
                if (item != null)
                {
                    sum += (dynamic)item;
                    count++;
                }
            }
            return sum / count;
        }
        
    }
}