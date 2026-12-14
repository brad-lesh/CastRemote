enum RemoteInputError: Error, Equatable {
    case unknownButton(String)
    case truncatedDescriptor
}
