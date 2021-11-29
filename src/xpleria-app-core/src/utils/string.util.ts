/**
 * A utilities class for strings.
 */
export class StringUtil {
  /**
   * Converts the given string to camel case.
   * @param str The string to be camelized. The seperator can be a space, hyphen or an underscore.
   * @param capitalizeFirstLetter A value indicating whether the first letter is to be capitalized.
   */
  public static camelize(str: string, capitalizeFirstLetter = false): string {
    const camelCase = str.replace(/^([A-Z])|[\s-_]+(\w)/g, (match, p1, p2, offset) => {
        return p2 ? p2.toUpperCase() : p1.toLowerCase();
    });

    if (capitalizeFirstLetter) {
      return camelCase.charAt(0).toUpperCase() + camelCase.slice(1);
    }

    return camelCase;
  }

  /**
   * Decamelizes the given camel case string with the given separator.
   * @param str The string to be decamelized.
   * @param separator The separator to be used after decamelizations.
   */
  public static decamelize(str: string, separator: string): string {
    return str
          .replace(/([a-z\d])([A-Z])/g, '$1' + separator + '$2')
          .replace(/([A-Z]+)([A-Z][a-z\d]+)/g, '$1' + separator + '$2')
          .toLowerCase();
  }
}
