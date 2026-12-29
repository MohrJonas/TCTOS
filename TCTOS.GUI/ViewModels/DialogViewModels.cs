using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Net;
using TCTOS.Abstractions;
using TCTOS.Abstractions.Data;
using TCTOS.Operations;

namespace TCTOS.GUI.ViewModels;

public abstract class DialogViewModel : ViewModelBase
{
    private string? _error;
    private bool _isBusy;

    protected DialogViewModel(string title, string confirmText = "OK")
    {
        Title = title;
        ConfirmText = confirmText;
        SubmitCommand = new RelayCommand(SubmitAsync);
        CancelCommand = new RelayCommand(() => CloseRequested?.Invoke(false));
    }

    public string Title { get; }
    public string ConfirmText { get; }

    public string? Error
    {
        get => _error;
        protected set
        {
            if (SetProperty(ref _error, value)) OnPropertyChanged(nameof(HasError));
        }
    }

    public bool HasError => !string.IsNullOrEmpty(Error);

    public bool IsBusy
    {
        get => _isBusy;
        protected set => SetProperty(ref _isBusy, value);
    }

    public RelayCommand SubmitCommand { get; }
    public RelayCommand CancelCommand { get; }
    public event Action<bool>? CloseRequested;

    protected void RequestClose(bool result) => CloseRequested?.Invoke(result);

    protected virtual string? Validate() => null;

    protected virtual Task<bool> CommitAsync() => Task.FromResult(true);

    private async Task SubmitAsync()
    {
        Error = Validate();
        if (Error is not null) return;
        if (await CommitAsync()) CloseRequested?.Invoke(true);
    }
}

public sealed class MessageDialogViewModel : DialogViewModel
{
    public MessageDialogViewModel(string title, string message, string confirmText, bool danger)
        : base(title, confirmText)
    {
        Message = message;
        Danger = danger;
    }

    public string Message { get; }
    public bool Danger { get; }
}

public sealed class FormDialogViewModel : DialogViewModel
{
    public FormDialogViewModel(string title, string message, IEnumerable<FormFieldItem> fields, string confirmText)
        : base(title, confirmText)
    {
        Message = message;
        Fields = new ObservableCollection<FormFieldItem>(fields);
    }

    public string Message { get; }
    public bool HasMessage => !string.IsNullOrEmpty(Message);
    public ObservableCollection<FormFieldItem> Fields { get; }
    public string[] Values { get; private set; } = Array.Empty<string>();

    protected override string? Validate()
    {
        var values = new string[Fields.Count];
        for (var i = 0; i < Fields.Count; i++)
        {
            var field = Fields[i];
            var value = field.Value.Trim();
            if (field.Required && value.Length == 0) return $"{field.Label} is required.";
            values[i] = value;
        }

        Values = values;
        return null;
    }
}

public sealed class ChooseDialogViewModel : DialogViewModel
{
    private string? _selectedOption;

    public ChooseDialogViewModel(string title, string message, IReadOnlyList<string> options, string confirmText)
        : base(title, confirmText)
    {
        Message = message;
        Options = options;
        _selectedOption = options.FirstOrDefault();
    }

    public string Message { get; }
    public IReadOnlyList<string> Options { get; }

    public string? SelectedOption
    {
        get => _selectedOption;
        set => SetProperty(ref _selectedOption, value);
    }

    protected override string? Validate() => SelectedOption is null ? "Select an option." : null;
}

public sealed class TextDialogViewModel : DialogViewModel
{
    private string _text;

    public TextDialogViewModel(string title, string text) : base(title, "Save")
    {
        _text = text;
    }

    public string Text
    {
        get => _text;
        set => SetProperty(ref _text, value);
    }
}

public sealed class FeatureChoice : ViewModelBase
{
    private bool _isSelected;
    private bool _isEnabled = true;

    public FeatureChoice(string name, string description)
    {
        Name = name;
        Description = description;
    }

    public string Name { get; }
    public string Description { get; }

    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }

    public bool IsEnabled
    {
        get => _isEnabled;
        set => SetProperty(ref _isEnabled, value);
    }
}

public sealed class ColorPreset
{
    public ColorPreset(string name, byte red, byte green, byte blue, Action<ColorItem> apply)
    {
        Name = name;
        Color = ColorItem.FromRgb(red, green, blue);
        ApplyCommand = new RelayCommand(() => apply(Color));
    }

    public string Name { get; }
    public ColorItem Color { get; }
    public RelayCommand ApplyCommand { get; }
}

public sealed class CreateContainerDialogViewModel : DialogViewModel
{
    private readonly Func<CreateContainerRequest, Task<string?>> _submit;
    private readonly Dictionary<string, HashSet<string>> _conflicts;
    private readonly IImageFetcher _imageFetcher;
    private readonly List<string> _allImages = [];
    private string _name = "";
    private string _image = "";
    private string _imageSearch = "";
    private bool _isImagePickerOpen;
    private bool _isLoadingImages;
    private string _description = "";
    private bool _privileged = false;
    private int _diskSize = 32;
    private Avalonia.Media.Color _pickerColor = Avalonia.Media.Color.FromRgb(0, 255, 0);
    private ColorItem _colorPreview = ColorItem.FromRgb(0, 255, 0);

    public CreateContainerDialogViewModel(
        IEnumerable<FeatureDescriptor> features,
        IImageFetcher imageFetcher,
        Func<CreateContainerRequest, Task<string?>> submit) : base("Create container", "Create")
    {
        _submit = submit;
        _imageFetcher = imageFetcher;
        OpenImagePickerCommand = new RelayCommand(() => { IsImagePickerOpen = true; });

        var descriptors = features.ToList();
        Features = new ObservableCollection<FeatureChoice>(
            descriptors.Select(f => new FeatureChoice(f.Name, f.Description)));
        _conflicts = BuildConflicts(descriptors);
        foreach (var feature in Features) feature.PropertyChanged += OnFeaturePropertyChanged;
        UpdateFeatureAvailability();

        Presets =
        [
            new ColorPreset("Red", 224, 27, 36, SetColor),
            new ColorPreset("Orange", 255, 120, 0, SetColor),
            new ColorPreset("Yellow", 246, 211, 45, SetColor),
            new ColorPreset("Green", 51, 209, 122, SetColor),
            new ColorPreset("Blue", 53, 132, 228, SetColor),
            new ColorPreset("Purple", 145, 65, 172, SetColor),
            new ColorPreset("Gray", 119, 118, 123, SetColor),
        ];
    }

    public string Name
    {
        get => _name;
        set => SetProperty(ref _name, value);
    }

    public string Image
    {
        get => _image;
        set
        {
            if (SetProperty(ref _image, value)) OnPropertyChanged(nameof(ImageDisplay));
        }
    }

    public string ImageDisplay => IsLoadingImages
        ? "Loading images..."
        : Image.Length > 0
            ? Image
            : _allImages.Count > 0 ? "Select image..." : "No images available";

    public string ImageSearch
    {
        get => _imageSearch;
        set
        {
            if (SetProperty(ref _imageSearch, value)) ApplyImageFilter();
        }
    }

    public bool IsImagePickerOpen
    {
        get => _isImagePickerOpen;
        set => SetProperty(ref _isImagePickerOpen, value);
    }

    public bool IsLoadingImages
    {
        get => _isLoadingImages;
        private set
        {
            if (!SetProperty(ref _isLoadingImages, value)) return;
            OnPropertyChanged(nameof(ImageDisplay));
            OnPropertyChanged(nameof(CanPickImage));
        }
    }

    public bool CanPickImage => !IsLoadingImages && _allImages.Count > 0;

    public ObservableCollection<string> FilteredImages { get; } = [];

    public RelayCommand OpenImagePickerCommand { get; }

    public string Description
    {
        get => _description;
        set => SetProperty(ref _description, value);
    }

    public Avalonia.Media.Color PickerColor
    {
        get => _pickerColor;
        set
        {
            if (SetProperty(ref _pickerColor, value)) UpdatePreview();
        }
    }

    public ColorItem ColorPreview
    {
        get => _colorPreview;
        private set => SetProperty(ref _colorPreview, value);
    }

    public IReadOnlyList<ColorPreset> Presets { get; }

    public ObservableCollection<FeatureChoice> Features { get; }

    public bool Privileged
    {
        get => _privileged;
        set => SetProperty(ref _privileged, value);
    }

    public int DiskSize
    {
        get => _diskSize;
        set => SetProperty(ref _diskSize, value);
    }

    protected override string? Validate() => Build().Error;

    protected override async Task<bool> CommitAsync()
    {
        var (error, request) = Build();
        if (request is null)
        {
            Error = error;
            return false;
        }

        IsBusy = true;
        try
        {
            Error = await _submit(request);
            return Error is null;
        }
        catch (Exception ex)
        {
            Error = ex.Message;
            return false;
        }
        finally
        {
            IsBusy = false;
        }
    }

    private (string? Error, CreateContainerRequest? Request) Build()
    {
        var name = Name.Trim();
        var image = Image.Trim();
        if (!NameValidator.IsValidContainerName(name)) return ("Container name is invalid.", null);
        if (image.Length == 0) return ("Image is required.", null);

        var selected = Features.Where(f => f.IsSelected).Select(f => f.Name).ToList();
        for (var i = 0; i < selected.Count; i++)
        {
            for (var j = i + 1; j < selected.Count; j++)
            {
                if (Conflicts(selected[i], selected[j]))
                    return ($"{selected[i]} and {selected[j]} cannot be used together.", null);
            }
        }

        var description = Description.Trim();
        var color = new Color { Red = PickerColor.R, Green = PickerColor.G, Blue = PickerColor.B };
        var request = new CreateContainerRequest(
            name,
            image,
            description.Length == 0 ? null : description,
            selected,
            color,
            Privileged,
            $"{DiskSize}GB"
        );
        return (null, request);
    }

    public void SelectImage(string image)
    {
        Image = image;
        ImageSearch = "";
        IsImagePickerOpen = false;
    }

    public async Task LoadImagesAsync()
    {
        IsLoadingImages = true;
        try
        {
            var result = await _imageFetcher.GetAllImagesAsync();
            if (result.HasFailed)
            {
                Error = $"Could not load images: {result.Exception?.Message}";
                return;
            }

            _allImages.Clear();
            _allImages.AddRange(result.GetOrThrow().OrderBy(static image => image, StringComparer.OrdinalIgnoreCase));
            ApplyImageFilter();
        }
        finally
        {
            IsLoadingImages = false;
        }
    }

    private void ApplyImageFilter()
    {
        var search = ImageSearch.Trim();
        FilteredImages.Clear();
        foreach (var image in _allImages.Where(image => image.Contains(search, StringComparison.OrdinalIgnoreCase)))
            FilteredImages.Add(image);
    }

    private void SetColor(ColorItem color)
    {
        PickerColor = Avalonia.Media.Color.FromRgb(color.Red, color.Green, color.Blue);
    }

    private void UpdatePreview() =>
        ColorPreview = ColorItem.FromRgb(PickerColor.R, PickerColor.G, PickerColor.B);


    private static Dictionary<string, HashSet<string>> BuildConflicts(IEnumerable<FeatureDescriptor> features)
    {
        var conflicts = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
        foreach (var feature in features)
        {
            foreach (var other in feature.ConflictsWith)
            {
                AddConflict(conflicts, feature.Name, other);
                AddConflict(conflicts, other, feature.Name);
            }
        }

        return conflicts;
    }

    private static void AddConflict(Dictionary<string, HashSet<string>> conflicts, string a, string b)
    {
        if (!conflicts.TryGetValue(a, out var set))
        {
            set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            conflicts[a] = set;
        }

        set.Add(b);
    }

    private bool Conflicts(string a, string b) =>
        _conflicts.TryGetValue(a, out var set) && set.Contains(b);

    private void OnFeaturePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(FeatureChoice.IsSelected)) UpdateFeatureAvailability();
    }

    private void UpdateFeatureAvailability()
    {
        var selected = Features.Where(f => f.IsSelected).Select(f => f.Name).ToList();
        foreach (var feature in Features)
        {
            feature.IsEnabled = feature.IsSelected || !selected.Any(s => Conflicts(feature.Name, s));
        }
    }
}

public sealed class CreateSnapshotDialogViewModel : DialogViewModel
{
    private readonly Func<string, Task<string?>> _submit;
    private string _snapshotName;

    public CreateSnapshotDialogViewModel(string defaultName, Func<string, Task<string?>> submit)
        : base("New snapshot", "Create")
    {
        _submit = submit;
        _snapshotName = defaultName;
    }

    public string SnapshotName
    {
        get => _snapshotName;
        set => SetProperty(ref _snapshotName, value);
    }

    protected override string? Validate() =>
        string.IsNullOrWhiteSpace(SnapshotName) ? "Snapshot name is required." : null;

    protected override async Task<bool> CommitAsync()
    {
        IsBusy = true;
        try
        {
            Error = await _submit(SnapshotName.Trim());
            return Error is null;
        }
        catch (Exception ex)
        {
            Error = ex.Message;
            return false;
        }
        finally
        {
            IsBusy = false;
        }
    }
}

public sealed class AddAclRuleDialogViewModel : DialogViewModel
{
    private string _ruleAction = "allow";
    private string _destination = "";
    private string _protocol = "";
    private string _port = "";
    private string _indexText = "";

    public AddAclRuleDialogViewModel() : base("Add rule", "Add")
    {
    }

    public string[] Actions { get; } = ["allow", "deny"];

    public string RuleAction
    {
        get => _ruleAction;
        set => SetProperty(ref _ruleAction, value);
    }

    public string Destination
    {
        get => _destination;
        set => SetProperty(ref _destination, value);
    }

    public string Protocol
    {
        get => _protocol;
        set => SetProperty(ref _protocol, value);
    }

    public string Port
    {
        get => _port;
        set => SetProperty(ref _port, value);
    }

    public string IndexText
    {
        get => _indexText;
        set => SetProperty(ref _indexText, value);
    }

    public AddAclRuleRequest? Result { get; private set; }

    protected override string? Validate()
    {
        Result = null;

        var destination = Destination.Trim();
        if (destination.Length == 0) return "Destination is required.";

        var protocol = Optional(Protocol);
        var port = Optional(Port);

        int? index = null;
        var indexText = IndexText.Trim();
        if (indexText.Length > 0)
        {
            if (!int.TryParse(indexText, out var parsedIndex)) return "Index must be a number.";
            index = parsedIndex;
        }

        var error = NetworkAclRuleValidator.ValidateAddRule(RuleAction, protocol, port, index);
        if (error is not null) return error;

        Result = new AddAclRuleRequest(RuleAction, destination, protocol, port, index);
        return null;
    }

    private static string? Optional(string value)
    {
        var trimmed = value.Trim();
        return trimmed.Length == 0 ? null : trimmed;
    }
}

public sealed class DoctorDialogViewModel : DialogViewModel
{
    private readonly Func<Task<string?>> _run;

    public DoctorDialogViewModel(Func<Task<string?>> run)
        : base("Doctor", "Close")
    {
        _run = run;
    }

    public async Task RunAsync()
    {
        IsBusy = true;
        Error = null;
        string? error;
        try
        {
            error = await _run();
        }
        catch (Exception ex)
        {
            error = ex.Message;
        }
        IsBusy = false;

        if (string.IsNullOrEmpty(error)) RequestClose(true);
        else Error = error;
    }
}
