using System;
using System.Runtime.CompilerServices;

namespace ContextStudy.RecordingSetup.Helpers
{
    [Serializable]
    public sealed class RingBuffer<T>
    {
        private readonly T[] _buffer;
        private int _head;   // next item to read
        private int _tail;   // next slot to write
        private int _count;

        public int Count
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => _count;
        }

        public int Capacity
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => _buffer.Length;
        }

        public bool IsEmpty
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => _count == 0;
        }

        public bool IsFull
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => _count == _buffer.Length;
        }

        public RingBuffer(int capacity)
        {
            if (capacity <= 0)
                throw new ArgumentOutOfRangeException(nameof(capacity));

            _buffer = new T[capacity];
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TryEnqueue(T item)
        {
            if (_count == _buffer.Length)
                return false;

            _buffer[_tail] = item;
            _tail++;
            if (_tail == _buffer.Length)
                _tail = 0;

            _count++;
            return true;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TryDequeue(out T item)
        {
            if (_count == 0)
            {
                item = default!;
                return false;
            }

            item = _buffer[_head];

            // Clear reference types to avoid keeping objects alive.
            _buffer[_head] = default!;

            _head++;
            if (_head == _buffer.Length)
                _head = 0;

            _count--;
            return true;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TryPeek(out T item)
        {
            if (_count == 0)
            {
                item = default!;
                return false;
            }

            item = _buffer[_head];
            return true;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Clear()
        {
            if (RuntimeHelpers.IsReferenceOrContainsReferences<T>())
            {
                Array.Clear(_buffer, 0, _buffer.Length);
            }

            _head = 0;
            _tail = 0;
            _count = 0;
        }
    }
}