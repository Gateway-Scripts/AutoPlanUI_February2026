using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Input;

namespace AutoPlanUI.Helpers
{
    public class ViewModelBase : INotifyPropertyChanged
    {
        // The PropertyChanged event is defined by the INotifyPropertyChanged interface.
        public event PropertyChangedEventHandler PropertyChanged;

        // This method is used to notify when a property value changes.
        protected virtual void OnPropertyChanged([CallerMemberName] string propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }

        // This method sets the value of a property and raises the PropertyChanged event if the value changes.
        protected bool SetProperty<T>(ref T field, T value, [CallerMemberName] string propertyName = null)
        {
            // Check if the new value is different from the old value.
            if (EqualityComparer<T>.Default.Equals(field, value))
                return false;

            // Update the field with the new value.
            field = value;

            // Notify that the property has changed.
            OnPropertyChanged(propertyName);
            return true;
        }
    }
    public class EventHelper
    {
        // Dictionary to hold event subscribers with event name and event data type
        private readonly Dictionary<string, List<Delegate>> _subscribers = new Dictionary<string, List<Delegate>>();

        /// <summary>
        /// Subscribes a handler to an event.
        /// </summary>
        /// <typeparam name="T">The type of the event data.</typeparam>
        /// <param name="eventName">The name of the event to subscribe to.</param>
        /// <param name="handler">The handler to invoke when the event is published.</param>
        public void Subscribe<T>(string eventName, Action<T> handler)
        {
            if (!_subscribers.ContainsKey(eventName))
            {
                _subscribers[eventName] = new List<Delegate>();
            }
            _subscribers[eventName].Add(handler);
        }

        /// <summary>
        /// Unsubscribes a handler from an event.
        /// </summary>
        /// <typeparam name="T">The type of the event data.</typeparam>
        /// <param name="eventName">The name of the event to unsubscribe from.</param>
        /// <param name="handler">The handler to remove.</param>
        public void Unsubscribe<T>(string eventName, Action<T> handler)
        {
            if (_subscribers.ContainsKey(eventName))
            {
                _subscribers[eventName].Remove(handler);
                if (_subscribers[eventName].Count == 0)
                {
                    _subscribers.Remove(eventName);
                }
            }
        }

        /// <summary>
        /// Publishes an event to all its subscribers.
        /// </summary>
        /// <typeparam name="T">The type of the event data.</typeparam>
        /// <param name="eventName">The name of the event to publish.</param>
        /// <param name="eventData">The data associated with the event.</param>
        public void Publish<T>(string eventName, T eventData)
        {
            if (_subscribers.ContainsKey(eventName))
            {
                // Create a copy of the subscribers list to prevent modification during iteration
                var subscribersCopy = new List<Delegate>(_subscribers[eventName]);
                foreach (var handler in subscribersCopy)
                {
                    if (handler is Action<T> typedHandler)
                    {
                        typedHandler.Invoke(eventData);
                    }
                    else
                    {
                        throw new InvalidOperationException($"Handler for event '{eventName}' is not of type Action<{typeof(T).Name}>.");
                    }
                }
            }
        }
    }
    // RelayCommand class to handle command binding in ViewModel.
    public class RelayCommand : ICommand
    {
        private readonly Action<object> _execute;
        private readonly Func<object, bool> _canExecute;

        // Event that gets fired when CanExecute changes.
        public event EventHandler CanExecuteChanged;

        // Constructor for commands without a condition.
        public RelayCommand(Action<object> execute) : this(execute, null) { }

        // Constructor for commands with a condition.
        public RelayCommand(Action<object> execute, Func<object, bool> canExecute)
        {
            _execute = execute ?? throw new ArgumentNullException(nameof(execute));
            _canExecute = canExecute;
        }

        // Determines if the command can be executed.
        public bool CanExecute(object parameter)
        {
            return _canExecute == null || _canExecute(parameter);
        }

        // Executes the command action.
        public void Execute(object parameter)
        {
            _execute(parameter);
        }
        // Raises the CanExecuteChanged event to notify the UI of state changes.
        public void RaiseCanExecuteChanged()
        {
            CanExecuteChanged?.Invoke(this, EventArgs.Empty);
        }
    }
}
