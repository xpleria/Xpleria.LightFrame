export class GeoUtil {
  public static earthRadius = 6371000;

  /**
   * Adds a positive or negative angle to a given angle.
   * @param angle The angle to which the increment angle is to be added.
   * @param increment The positive or negative angle that is to be added.
   */
  public static addAngle(angle: number, increment: number): number {
    angle += increment;
    while (angle >= 360) {
      angle -= 360;
    }

    while (angle < 0) {
      angle += 360;
    }

    return angle;
  }

  /**
   * Checks whether the first angle is closer to the reference or not. Returns true if it is.
   * @param angle The reference angle.
   * @param firstAngle The first angle that will be used to measure angular distance.
   * @param secondAngle The second angle that will be used to measure angular distance.
   * @returns Returns `true` if the first angle is closer to reference angle.
   */
  public static angleIsCloser(angle: number, firstAngle: number, secondAngle: number): boolean {
    let firstDifference = Math.abs(angle - firstAngle);
    if (firstDifference > 180) {
      firstDifference = 360 - firstDifference;
    }

    let secondDifference = Math.abs(angle - secondAngle);
    if (secondDifference > 180) {
      secondDifference = 360 - secondDifference;
    }

    return firstDifference < secondDifference;
  }

  /**
   * Checks whether the given reference angle is in the hemisphere defined by the starting angle.
   * @param angle The reference angle that is to be checked if it is in the hemisphere.
   * @param start The starting angle of the hemisphere.
   * @param clockwise Whether the hemisphere is in clockwise direction from the starting angle. Default: `true`
   * @returns Returns `true` if the reference angle is inside the hemisphere.
   */
  public static angleIsInHemisphere(angle: number, start: number, clockwise = true): boolean {
    const end = this.addAngle(start, 180);

    let isInHemisphere = false;

    if (start < end) {
      isInHemisphere = angle >= start && angle < end;
    } else {
      isInHemisphere = (angle >= 0 && angle < end) || (angle >= start && angle <= 360);
    }
    if (!clockwise) {
      isInHemisphere = !isInHemisphere;
    }

    return isInHemisphere;
  }

  /**
   * Calculates the azimuth of the given two coordinates.
   * @param coordinates An array of coordinates where each element is an integer array with the format: [lat, lng, alt].
   */
  public static calculateAzimuth(coordinates: Array<Coordinates>): number {
    if (coordinates.length < 2) {
      console.error('Less than two coordinates passed.');
      return 0;
    }

    const latitude1 = coordinates[0].latitude * Math.PI / 180;
    const latitude2 = coordinates[1].latitude * Math.PI / 180;
    const longitude1 = coordinates[0].longitude * Math.PI / 180;
    const longitude2 = coordinates[1].longitude * Math.PI / 180;
    const dLatitude = latitude2 - latitude1;
    const dLongitude = longitude2 - longitude1;

    const y = Math.sin(dLongitude) * Math.cos(latitude2);
    const x = Math.cos(latitude1) * Math.sin(latitude2) - Math.sin(latitude1) * Math.cos(latitude2) * Math.cos(dLongitude);

    return (Math.atan2(y, x) * 180 / Math.PI + 360) % 360;
  }

  /**
   * Calculates the destination coordinates from the start point, distance and heading angle.
   * @param coordinates The start coordinates.
   * @param distance The distance at which the destination coordinates are located.
   * @param heading The heading angle of the direction from the start coordinates to the destination coordinates.
   */
  public static calculateDestinationCoordinates(coordinates: Coordinates, distance: number, heading: number): Coordinates {
    const angularDistance = distance / this.earthRadius; // radians
    const trueCourse = heading * Math.PI / 180;

    const newLatRadians = Math.asin(Math.sin(Math.PI * coordinates.latitude / 180) * Math.cos(angularDistance)
        + Math.cos(Math.PI * coordinates.latitude / 180) * Math.sin(angularDistance) * Math.cos(trueCourse));

    const dLngRadians = Math.atan2(Math.sin(trueCourse) * Math.sin(angularDistance) * Math.cos(Math.PI * coordinates.latitude / 180),
        Math.cos(angularDistance) - Math.sin(Math.PI * coordinates.latitude / 180) * Math.sin(newLatRadians));

    const newLngRadians = ((Math.PI * coordinates.longitude / 180 + dLngRadians + Math.PI) % (2 * Math.PI)) - Math.PI;

    return new Coordinates(newLatRadians * 180 / Math.PI, newLngRadians * 180 / Math.PI);
  }

  /**
   * Calculates the distance between the given coordinates.
   * @param first The coordinates of the first point.
   * @param second The coordinates of the second point.
   */
  public static calculateDistance(first: Coordinates, second: Coordinates): number {
    if (first.latitude > 90 || first.latitude < -90 || first.longitude > 180 || first.longitude < -180 ||
      first.latitude > 90 || first.latitude < -90 || first.longitude > 180 || first.longitude < -180) {
      throw new Error(`Invalid Coordinates: [${first.latitude}, ${first.longitude}], [${second.latitude}, ${second.longitude}]`);
    }

    const deltaLat = Math.PI * (second.latitude - first.latitude) / 180;
    const deltaLon = Math.PI * (second.longitude - first.longitude) / 180;

    const lat1Radians = Math.PI * first.latitude / 180;
    const lat2Radians = Math.PI * second.latitude / 180;

    const a = Math.sin(deltaLat / 2) * Math.sin(deltaLat / 2) +
            Math.sin(deltaLon / 2) * Math.sin(deltaLon / 2) * Math.cos(lat1Radians) * Math.cos(lat2Radians);
    const c = 2 * Math.atan2(Math.sqrt(a), Math.sqrt(1 - a));
    return this.earthRadius * c;
  }

  /**
   * Calculates the grazing angle, given the altitude and the slant range.
   * @param altitude The altitude of the point in air.
   * @param slantRange The slant range to the point on ground.
   */
  public static calculateGrazingAngle(altitude: number, slantRange: number): number {
    const numerator = Math.pow(altitude + this.earthRadius, 2) - Math.pow(this.earthRadius, 2) - Math.pow(slantRange, 2);
    const denominator = 2 * this.earthRadius * slantRange;
    return Math.asin(numerator / denominator) * 180 / Math.PI;
  }

  /**
   * Calculates the ground range, given the grazing angle and the slant range.
   * @param grazingAngle The grazing angle at the ground.
   * @param slantRange The slant range to the point on the ground.
   */
  public static calculateGroundRange(grazingAngle: number, slantRange: number): number {
    const numerator = this.earthRadius
                    + slantRange * Math.sin(Math.PI * grazingAngle / 180);
    const denominator = Math.sqrt(
      Math.pow(this.earthRadius, 2) + Math.pow(slantRange, 2) +
      2 * this.earthRadius * slantRange * Math.sin(Math.PI * grazingAngle / 180)
    );
    const altitude = denominator - this.earthRadius;
    const groundRange = this.earthRadius * Math.acos(numerator / denominator);

    return groundRange;
  }

  /**
   * Calculates the ground range, given the altitude and the grazing angle and the slant range constraints.
   * @param altitude The altitude of the point in air.
   * @param grazingAngle The grazing angle at the ground.
   * @param slantRangeMin The minimum possible slant range.
   * @param slantRangeMax The maximum possible slant range.
   */
  public static calculateGroundRangeFromAltitude(altitude: number, grazingAngle: number, slantRangeMin = 0, slantRangeMax = 0): number {
    let slantRange = this.calculateSlantRangeFromGrazingAngle(altitude, grazingAngle);
    if (slantRangeMax !== 0 && slantRange > slantRangeMax) {
      slantRange = slantRangeMax;
      grazingAngle = this.calculateGrazingAngle(altitude, slantRange);
    } else if (slantRange < slantRangeMin) {
      slantRange = slantRangeMin;
      grazingAngle = this.calculateGrazingAngle(altitude, slantRange);
    }
    return this.calculateGroundRange(grazingAngle, slantRange);
  }

  /**
   * Calculates the slant range, given the altitude and the ground range.
   * @param altitude The altitude of the point in air.
   * @param groundRange The ground range to the point on the ground.
   */
  public static calculateSlantRange(altitude: number, groundRange: number): number {
    return Math.sqrt(Math.pow(this.earthRadius, 2) + Math.pow(this.earthRadius + altitude, 2)
      - 2 * (altitude + this.earthRadius) * this.earthRadius * Math.cos(groundRange / this.earthRadius));
  }

  /**
   * Calculates the slant range, given the altitude and the grazing angle.
   * @param altitude The altitude of the point in air.
   * @param grazingAngle The grazing angle at the ground.
   */
  public static calculateSlantRangeFromGrazingAngle(altitude: number, grazingAngle: number): number {
    return - this.earthRadius * Math.sin(Math.PI * grazingAngle / 180) +
    Math.sqrt(Math.pow(this.earthRadius * Math.sin(Math.PI * grazingAngle / 180), 2) +
    Math.pow(altitude, 2) + 2 * altitude * this.earthRadius);
  }

  /**
   * Formats the coordinates according to the given format.
   * 
   * Examples:
   * 'LAT.DEG.0' => N65° 33' 54",
   * 'LNG.DCM.4' => E132° 27.7316',
   * 'LAT.DEC.3' => N65.579°
   * @param value The coordinate value to be formatted.
   * @param format The format to be used.
   */
  public static formatCoordinates(value: number, format?: string): string {
    if (!format) {
      format = value > 90 ? 'LNG.DEG.0' : 'LAT.DEG.0'
    }

    const args = format.split('.');
    let str = '';

    switch (args[0]) {
      case 'LAT':
        str += value > 0 ? 'N' : 'S';
        value = Math.abs(value);
        str += value < 10 ? '0' : '';
        break;
      case 'LNG':
        str += value > 0 ? 'E' : 'W';
        value = Math.abs(value);
        str += value < 10 ? '00' : value < 100 ? '0' : '';
        break;
      default:
        value = Math.abs(value);
        return value + '';
    }

    const decimalPlaces = parseInt(args[2], 10);
    let degrees: number;
    let minutes: number;
    let factor: number;

    switch (args[1]) {
      case 'DEG':
        degrees = Math.floor(value);
        const temp = (value - degrees) * 60;
        minutes = Math.floor(temp);
        const seconds = Math.round((temp - minutes) * 60);
        str += degrees + '° ' + (minutes < 10 ? '0' : '') + minutes + '\' ' + (seconds < 10 ? '0' : '') + seconds + '"';
        break;
      case 'DCM':
        degrees = Math.floor(value);
        minutes = (value - degrees) * 60;
        factor = Math.pow(10, decimalPlaces);
        str += degrees + '° ' + (minutes < 10 ? '0' : '') + (Math.round(minutes * factor) / factor).toFixed(decimalPlaces) + '\'';
        break;
      case 'DEC':
      default:
        if (isNaN(decimalPlaces)) {
          return str + parseFloat(value + '').toFixed(2);
        }

        factor = Math.pow(10, decimalPlaces);
        str += parseFloat((Math.round(value * factor) / factor) + '').toFixed(decimalPlaces) + '°';
        break;
    }

    return str;
  }

  /**
   * Gets the lower difference between the two given angles.
   * @param firstAngle The first angle.
   * @param secondAngle The second angle.
   */
  public static lowerDifferenceAngle(firstAngle: number, secondAngle: number): number {
    let difference = Math.abs(firstAngle - secondAngle);
    if (difference > 180) {
      difference = 360 - difference;
    }

    return difference;
  }

  /**
   * Gets the mean angle from the given angles.
   * @param firstAngle The first angle.
   * @param secondAngle The second angle.
   */
  public static meanAngle(firstAngle: number, secondAngle: number): number {
    const x = Math.cos(firstAngle * Math.PI / 180) + Math.cos(secondAngle * Math.PI / 180);
    const y = Math.sin(firstAngle * Math.PI / 180) + Math.sin(secondAngle * Math.PI / 180);

    return Math.atan2(y, x) * 180 / Math.PI;
  }

  /**
   * Parses the coordinate from the given string value to a number.
   * Supported formats:
   * 1. `N09.795` or `E009.795` or `-9.795`
   * 2. `N09.79° 32.5688'` or `E009.79° 32.5688'`
   * 3. `N09.79° 32' 34"` or `E009.79° 32' 34"`
   * @param value Coordinate string in one of the supported formats.
   */
  public static parseCoordinate(value: string): number {
    value = value.trim();
    let coordinate = NaN;

    let prefix = value.charAt(0).toUpperCase();
    if (prefix !== 'N' && prefix !== 'E' && prefix !== 'W' && prefix !== 'S') {
      prefix = '';
    }

    let sign = 1;
    if (prefix === 'W' || prefix === 'S') {
      sign = -1;
    }

    if (value.charAt(0) !== '-' && isNaN(parseInt(value.charAt(0), 10))) {
      value = value.slice(1);
    }

    if (value.indexOf(' ') === -1) {
      if (isNaN(parseInt(value.charAt(value.length - 1), 10))) {
        value = value.slice(0, value.length - 1);
      }

      coordinate = parseFloat(value) * sign;
    } else {
      value = value.replace(/ +(?= )/g, '');
      const parts = value.split(' ');

      if (parts.length <= 3) {
        coordinate = 0;
        for (let i = 0; i < parts.length; i++) {
          let temp = parts[i];
          if (isNaN(parseInt(temp.charAt(temp.length - 1), 10))) {
            temp = temp.slice(0, temp.length - 1);
          }

          const tempParsed = parseFloat(temp);

          if (isNaN(tempParsed)) {
            return NaN;
          } else {
            coordinate += tempParsed / Math.pow(60, i);
          }
        }

        if (prefix === 'E' || prefix === 'W') {
          if (coordinate > 180) {
            coordinate = 180;
          }
        } else if (prefix === 'N' || prefix === 'S') {
          if (coordinate > 90) {
            coordinate = 90;
          }
        } else if (coordinate > 180) {
          coordinate = 180; // TODO: Take optional parameter latitude/longitude
        }

        coordinate *= sign;
      }
    }

    return coordinate;
  }
}

export class Coordinates {
  constructor(public latitude: number, public longitude: number, public altitude = 0) { }
}
