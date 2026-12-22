param(
    [string[]] $PublishedTags = @(),
    [DateTimeOffset] $Now = [DateTimeOffset]::UtcNow
)
$month = $Now.ToOffset([TimeSpan]::FromHours(8)).ToString('yy.MM', [CultureInfo]::InvariantCulture)
$pattern = '^v?' + [regex]::Escape($month) + '\.([1-9][0-9]*)$'
$index = 1
foreach ($tag in $PublishedTags) {
    if ($tag -match $pattern) {
        $index = [Math]::Max($index, 1 + [int]$Matches[1])
    }
}
"$month.$index"
