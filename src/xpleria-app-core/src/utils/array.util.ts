/**
 * A utilities class for arrays.
 */
export class ArrayUtil {
  /**
   * Sorts an array by comparing the given property. The type of the
   * value of the property can either be number, string or boolean.
   * @param array The array to be sorted.
   * @param property The property that is to be used for comparison during the sort.
   * @param descending The property that is to be used for comparison during the sort.
   */
  public static sort(array: Array<any>, property: Array<string>, descending = false): void {
    array.sort((a, b) => {
      let value1 = ArrayUtil.getProperty(a, property);
      let value2 = ArrayUtil.getProperty(b, property);

      if (value1 === value2) {
        return 0;
      }

      if (!value1 && !value2) {
        return 0;
      }

      if (!value1) {
        return descending ? 1 : -1;
      }

      if (!value2) {
        return descending ? -1 : 1;
      }

      if (typeof value1 === 'string' || value1 instanceof String) {
        value1 = value1.toLowerCase();
        if (typeof value2 === 'string' || value2 instanceof String) {
          value2 = value2.toLowerCase();
        }
      }

      if (value1 < value2) {
        return descending ? 1 : -1;
      }

      if (value1 > value2) {
        return descending ? -1 : 1;
      }

      return 0;
    });
  }

  private static getProperty(obj: any, properties: Array<string>): any {
    if (obj[properties[0]]) {
      if (properties.length === 1) {
        return obj[properties[0]];
      } else {
        return ArrayUtil.getProperty(obj[properties[0]], properties.slice(1));
      }
    } else {
      return null;
    }
  }
}
