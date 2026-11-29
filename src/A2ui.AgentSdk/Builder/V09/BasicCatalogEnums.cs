namespace A2ui.AgentSdk.Builder.V09;

public enum TextVariant
{
    [BuilderEnumValue("h1")] H1,
    [BuilderEnumValue("h2")] H2,
    [BuilderEnumValue("h3")] H3,
    [BuilderEnumValue("h4")] H4,
    [BuilderEnumValue("h5")] H5,
    [BuilderEnumValue("caption")] Caption,
    [BuilderEnumValue("body")] Body,
}

public enum ImageFit
{
    [BuilderEnumValue("contain")] Contain,
    [BuilderEnumValue("cover")] Cover,
    [BuilderEnumValue("fill")] Fill,
    [BuilderEnumValue("none")] None,
    [BuilderEnumValue("scaleDown")] ScaleDown,
}

public enum ImageVariant
{
    [BuilderEnumValue("icon")] Icon,
    [BuilderEnumValue("avatar")] Avatar,
    [BuilderEnumValue("smallFeature")] SmallFeature,
    [BuilderEnumValue("mediumFeature")] MediumFeature,
    [BuilderEnumValue("largeFeature")] LargeFeature,
    [BuilderEnumValue("header")] Header,
}

public enum IconName
{
    [BuilderEnumValue("accountCircle")] AccountCircle,
    [BuilderEnumValue("add")] Add,
    [BuilderEnumValue("arrowBack")] ArrowBack,
    [BuilderEnumValue("arrowForward")] ArrowForward,
    [BuilderEnumValue("attachFile")] AttachFile,
    [BuilderEnumValue("calendarToday")] CalendarToday,
    [BuilderEnumValue("call")] Call,
    [BuilderEnumValue("camera")] Camera,
    [BuilderEnumValue("check")] Check,
    [BuilderEnumValue("close")] Close,
    [BuilderEnumValue("delete")] Delete,
    [BuilderEnumValue("download")] Download,
    [BuilderEnumValue("edit")] Edit,
    [BuilderEnumValue("event")] Event,
    [BuilderEnumValue("error")] Error,
    [BuilderEnumValue("fastForward")] FastForward,
    [BuilderEnumValue("favorite")] Favorite,
    [BuilderEnumValue("favoriteOff")] FavoriteOff,
    [BuilderEnumValue("folder")] Folder,
    [BuilderEnumValue("help")] Help,
    [BuilderEnumValue("home")] Home,
    [BuilderEnumValue("info")] Info,
    [BuilderEnumValue("locationOn")] LocationOn,
    [BuilderEnumValue("lock")] Lock,
    [BuilderEnumValue("lockOpen")] LockOpen,
    [BuilderEnumValue("mail")] Mail,
    [BuilderEnumValue("menu")] Menu,
    [BuilderEnumValue("moreVert")] MoreVert,
    [BuilderEnumValue("moreHoriz")] MoreHoriz,
    [BuilderEnumValue("notificationsOff")] NotificationsOff,
    [BuilderEnumValue("notifications")] Notifications,
    [BuilderEnumValue("pause")] Pause,
    [BuilderEnumValue("payment")] Payment,
    [BuilderEnumValue("person")] Person,
    [BuilderEnumValue("phone")] Phone,
    [BuilderEnumValue("photo")] Photo,
    [BuilderEnumValue("play")] Play,
    [BuilderEnumValue("print")] Print,
    [BuilderEnumValue("refresh")] Refresh,
    [BuilderEnumValue("rewind")] Rewind,
    [BuilderEnumValue("search")] Search,
    [BuilderEnumValue("send")] Send,
    [BuilderEnumValue("settings")] Settings,
    [BuilderEnumValue("share")] Share,
    [BuilderEnumValue("shoppingCart")] ShoppingCart,
    [BuilderEnumValue("skipNext")] SkipNext,
    [BuilderEnumValue("skipPrevious")] SkipPrevious,
    [BuilderEnumValue("star")] Star,
    [BuilderEnumValue("starHalf")] StarHalf,
    [BuilderEnumValue("starOff")] StarOff,
    [BuilderEnumValue("stop")] Stop,
    [BuilderEnumValue("upload")] Upload,
    [BuilderEnumValue("visibility")] Visibility,
    [BuilderEnumValue("visibilityOff")] VisibilityOff,
    [BuilderEnumValue("volumeDown")] VolumeDown,
    [BuilderEnumValue("volumeMute")] VolumeMute,
    [BuilderEnumValue("volumeOff")] VolumeOff,
    [BuilderEnumValue("volumeUp")] VolumeUp,
    [BuilderEnumValue("warning")] Warning,
}

public enum FlexJustify
{
    [BuilderEnumValue("start")] Start,
    [BuilderEnumValue("center")] Center,
    [BuilderEnumValue("end")] End,
    [BuilderEnumValue("spaceBetween")] SpaceBetween,
    [BuilderEnumValue("spaceAround")] SpaceAround,
    [BuilderEnumValue("spaceEvenly")] SpaceEvenly,
    [BuilderEnumValue("stretch")] Stretch,
}

public enum FlexAlign
{
    [BuilderEnumValue("center")] Center,
    [BuilderEnumValue("end")] End,
    [BuilderEnumValue("start")] Start,
    [BuilderEnumValue("stretch")] Stretch,
}

public enum ListDirection
{
    [BuilderEnumValue("vertical")] Vertical,
    [BuilderEnumValue("horizontal")] Horizontal,
}

public enum ListAlign
{
    [BuilderEnumValue("start")] Start,
    [BuilderEnumValue("center")] Center,
    [BuilderEnumValue("end")] End,
    [BuilderEnumValue("stretch")] Stretch,
}

public enum DividerAxis
{
    [BuilderEnumValue("horizontal")] Horizontal,
    [BuilderEnumValue("vertical")] Vertical,
}

public enum ButtonVariant
{
    [BuilderEnumValue("default")] Default,
    [BuilderEnumValue("primary")] Primary,
    [BuilderEnumValue("borderless")] Borderless,
}

public enum TextFieldVariant
{
    [BuilderEnumValue("longText")] LongText,
    [BuilderEnumValue("number")] Number,
    [BuilderEnumValue("shortText")] ShortText,
    [BuilderEnumValue("obscured")] Obscured,
}

public enum ChoicePickerVariant
{
    [BuilderEnumValue("multipleSelection")] MultipleSelection,
    [BuilderEnumValue("mutuallyExclusive")] MutuallyExclusive,
}

public enum ChoicePickerDisplayStyle
{
    [BuilderEnumValue("checkbox")] Checkbox,
    [BuilderEnumValue("chips")] Chips,
}
