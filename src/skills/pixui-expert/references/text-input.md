# TextInput

`TextInput` edits a string state or accepts a bound string property.

```csharp
State<string> name = "";

new TextInput(name)
{
    Width = 200,
    HintText = "Name",
    Prefix = new Icon(MaterialIcons.Person),
    Border = new UnderlineInputBorder(Colors.Gray),
    OnCommitChanges = value => Console.WriteLine(value)
};
```

Set `Readonly`, `IsObscure`, `HintText`, `Prefix`, `Suffix`, or `Border` as needed.
